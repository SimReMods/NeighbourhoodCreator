using System.Numerics;
using NeighbourhoodCreator.Core.Lots;
using NeighbourhoodCreator.Core.Geometry;
using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Core.Editing;

public enum LotIssueSeverity { Warning, Error }

public sealed record LotIssue(LotIssueSeverity Severity, string Message);

/// <summary>A candidate lot position with everything wrong with it.</summary>
public sealed record LotPlacement(Lot Candidate, float GroundHeight, RectF MapRect, IReadOnlyList<LotIssue> Issues)
{
    public bool IsValid => Issues.All(i => i.Severity != LotIssueSeverity.Error);
}

/// <summary>
/// Snaps square lots onto roads: the lot's 11-tile road strip is laid over a road cell, the rest of the lot
/// extends away from the road. Near a crossing the lot also snaps to the road grid so a side strip lands on the
/// crossing road (a corner lot); every edge whose strip lies on road becomes a road edge. Also validates lots
/// against the 800x600 map.
/// </summary>
public sealed class LotPlacer
{
    private readonly ILotMapLayout _layout;

    public LotPlacer(ILotMapLayout layout) => _layout = layout;

    public ILotMapLayout Layout => _layout;

    /// <summary>
    /// Best placement of <paramref name="template"/> (its size/margins are used) near the cursor, or null if no road
    /// cell is within <paramref name="searchRadius"/> tiles.
    /// </summary>
    /// <param name="preferCorners">Pull towards corner positions (a lot on two roads) near the cursor; off: the
    /// nearest frontage, even beside a junction (the editor's Ctrl).</param>
    public LotPlacement? Snap(Neighbourhood nb, Vector2 cursor, Lot template, float searchRadius = 90, bool preferCorners = true)
    {
        if (template.NoRoadStrip) return SnapStripless(nb, cursor, template, searchRadius);
        var roads = nb.Roads;
        int size = template.Size;
        var (ccx, ccy) = roads.CellAt(cursor.X, cursor.Y);
        int reach = (int)MathF.Ceiling(searchRadius / roads.CellSize);

        // A corner position wins over a free one this close (tiles) to the cursor.
        float cornerPull = preferCorners ? roads.CellSize * 0.9f : 0;
        Lot? best = null;
        float bestScore = float.MaxValue;
        for (int cy = ccy - reach; cy <= ccy + reach; cy++)
        for (int cx = ccx - reach; cx <= ccx + reach; cx++)
        {
            if (!roads.IsRoad(cx, cy)) continue;
            var cell = roads.CellRect(cx, cy);
            foreach (var edge in Enum.GetValues<LotEdge>())
            foreach (int along in AlongCandidates(roads, cell, edge, size, cursor))
            {
                var c = template.Clone();
                c.RoadEdge = edge;
                (c.TileX, c.TileY) = Position(cell, edge, size, along, c.FrontDepth(edge));
                // Only a lot whose main strip lies fully on the road can pick up side roads (a corner lot).
                // Side roads come from where the lot is now, never from where it was (a moved lot keeps none of them).
                c.ExtraRoadEdges = RoadCoverage(roads, c.RoadStrip) >= 0.999f ? DetectExtraEdges(roads, c) : [];
                var b = c.Buildable;
                if (b.Width <= 0 || b.Height <= 0 || roads.Overlaps(b)) continue; // lot would extend over a road: not a frontage
                var center = new Vector2(b.X + b.Width / 2f, b.Y + b.Height / 2f);
                float score = Vector2.Distance(center, cursor) - (c.ExtraRoadEdges.Count > 0 ? cornerPull : 0);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = c;
                }
            }
        }
        return best is null ? null : Evaluate(nb, best, template);
    }

    /// <summary>
    /// The expansion maps' lots have no road strip, and their roads do not follow the 11-tile grid the way the home
    /// maps' do. Downtown packs 43-tile lots edge to edge, each street running inside the lots on both sides of it: a
    /// lot's edge lies on the street's centre line, with a 7-tile locked road and sidewalk inside the lot there and a
    /// 1-tile margin where it meets the next lot. Vacation Island, Studio Town and Magic Town scatter their lots beside
    /// the roads. So the lot follows the cursor and each of its axes snaps, when close, to a road (Downtown: its centre
    /// line; elsewhere: its edge, the lot beside it) or to another lot's edge. On Downtown the margins then come from
    /// which sides run along a road.
    /// </summary>
    private LotPlacement? SnapStripless(Neighbourhood nb, Vector2 cursor, Lot template, float searchRadius)
    {
        var roads = nb.Roads;
        bool downtown = nb.Settings.Region == NeighbourhoodRegion.Downtown;
        int size = template.Size;
        var (ccx, ccy) = roads.CellAt(cursor.X, cursor.Y);
        int reach = (int)MathF.Ceiling(searchRadius / roads.CellSize);

        // Where the lot may start, per axis: on Downtown with an edge on a road's centre line; elsewhere beside the road
        // (just past either side of it); and against or in line with other lots.
        var xs = new HashSet<int>();
        var ys = new HashSet<int>();
        for (int cy = ccy - reach; cy <= ccy + reach; cy++)
        for (int cx = ccx - reach; cx <= ccx + reach; cx++)
        {
            if (!roads.IsRoad(cx, cy)) continue;
            var cell = roads.CellRect(cx, cy);
            bool vertical = roads.IsRoad(cx, cy - 1) || roads.IsRoad(cx, cy + 1);
            bool horizontal = roads.IsRoad(cx - 1, cy) || roads.IsRoad(cx + 1, cy);
            if (vertical || !horizontal)
            {
                if (downtown) { xs.Add(cell.X + cell.Width / 2); xs.Add(cell.X + cell.Width / 2 - size); }
                else { xs.Add(cell.Right); xs.Add(cell.X - size); }
            }
            if (horizontal || !vertical)
            {
                if (downtown) { ys.Add(cell.Y + cell.Height / 2); ys.Add(cell.Y + cell.Height / 2 - size); }
                else { ys.Add(cell.Bottom); ys.Add(cell.Y - size); }
            }
        }
        foreach (var other in nb.Lots)
        {
            if (other.Id == template.Id) continue;
            var f = other.Footprint;
            foreach (int x in new[] { f.Right, f.X - size, f.X, f.Right - size }) xs.Add(x);
            foreach (int y in new[] { f.Bottom, f.Y - size, f.Y, f.Bottom - size }) ys.Add(y);
        }

        // Per axis: the nearby snaps, nearest first, then the free position (centred on the cursor) as a fallback; the
        // first combination that makes a valid lot wins (a snap that overlaps a neighbour gives way to the next one).
        List<(int Start, float Cost)> Axis(float centre, HashSet<int> starts)
        {
            int free = (int)MathF.Round(centre - size / 2f);
            var snaps = starts.Select(s => (Start: s, Cost: MathF.Abs(s - free))).Where(s => s.Cost < size * 0.35f)
                .OrderBy(s => s.Cost).Take(5).ToList();
            snaps.Add((free, size));   // free: only when no snap works
            return snaps;
        }
        var axisX = Axis(cursor.X, xs);
        var axisY = Axis(cursor.Y, ys);
        LotPlacement? nearest = null;
        foreach (var (x, y) in axisX.SelectMany(x => axisY.Select(y => (x, y))).OrderBy(p => p.x.Cost + p.y.Cost)
                     .Select(p => (p.x.Start, p.y.Start)))
        {
            var c = template.Clone();
            (c.TileX, c.TileY) = (x, y);
            c.RoadEdge = LotEdge.MinY;
            c.ExtraRoadEdges = [];
            if (downtown) c.Margins = DowntownMargins(roads, c.Footprint);
            var placement = Evaluate(nb, c, template);
            if (placement.IsValid) return placement;
            nearest ??= placement;
        }
        return nearest;
    }

    /// <summary>
    /// Downtown's margins for a lot (clockwise from its min-Y edge): 7 (the locked road and sidewalk) on a side whose
    /// edge runs along a road's centre line for most of its length, 1 elsewhere, as on the game's lots.
    /// </summary>
    private static int[] DowntownMargins(RoadNetwork roads, RectI f)
    {
        bool AlongX(int y) => Enumerable.Range(f.X, f.Width).Count(x => roads.IsRoadAt(x + 0.5f, y + 0.5f)) * 2 >= f.Width;
        bool AlongY(int x) => Enumerable.Range(f.Y, f.Height).Count(y => roads.IsRoadAt(x + 0.5f, y + 0.5f)) * 2 >= f.Height;
        // The edge line itself may fall on either side of a cell boundary: look at the tile row/column on the line.
        return [AlongX(f.Y) ? 7 : 1, AlongY(f.Right - 1) || AlongY(f.Right) ? 7 : 1, AlongX(f.Bottom - 1) || AlongX(f.Bottom) ? 7 : 1, AlongY(f.X) ? 7 : 1];
    }

    /// <summary>Edges other than the main one whose strip lies entirely on road.</summary>
    public static List<LotEdge> DetectExtraEdges(RoadNetwork roads, Lot lot) =>
        Enum.GetValues<LotEdge>()
            .Where(e => e != lot.RoadEdge && RoadCoverage(roads, Lot.StripRect(lot.Footprint, e, Lot.RoadStripDepth)) >= 0.999f)
            .ToList();

    /// <summary>
    /// Start positions of the lot along its road: centred on the cursor, plus the nearby positions where one of its
    /// side edges lines up with a road grid line (so a crossing road can carry a side strip).
    /// </summary>
    private static IEnumerable<int> AlongCandidates(RoadNetwork roads, RectI cell, LotEdge edge, int size, Vector2 cursor)
    {
        bool alongX = edge is LotEdge.MinY or LotEdge.MaxY;
        int lo = alongX ? cell.X : cell.Y, hi = alongX ? cell.Right : cell.Bottom;
        int Clamp(int v) => Math.Clamp(v, lo - size + 1, hi - 1);
        int free = Clamp((int)MathF.Round((alongX ? cursor.X : cursor.Y) - size / 2f));
        yield return free;
        // The grid lines at and after the lot's start and end.
        int Cell(int v) => alongX ? roads.CellAt(v, cell.Y).Cx : roads.CellAt(cell.X, v).Cy;
        int Line(int i) => alongX ? roads.CellRect(i, 0).X : roads.CellRect(0, i).Y;
        int start = Cell(free), end = Cell(free + size);
        foreach (int s in new[] { Line(start), Line(start + 1), Line(end) - size, Line(end + 1) - size })
            if (s != free && Clamp(s) == s) yield return s;
    }

    /// <summary>The lot's corner for a road cell: the part of the lot that lies on the road (<paramref name="depth"/>
    /// tiles: the 11-tile strip fills the cell; a strip-less lot's front margin) ends at the cell's far side.</summary>
    private static (int X, int Y) Position(RectI cell, LotEdge edge, int size, int along, int depth) => edge switch
    {
        LotEdge.MinY => (along, cell.Bottom - depth),
        LotEdge.MaxY => (along, cell.Y + depth - size),
        LotEdge.MinX => (cell.Right - depth, along),
        _ => (cell.X + depth - size, along),
    };

    /// <summary>Validates a lot at its current position. <paramref name="ignore"/> is the lot being moved, if any.</summary>
    public LotPlacement Evaluate(Neighbourhood nb, Lot lot, Lot? ignore = null)
    {
        var issues = new List<LotIssue>();
        var sq = lot.Footprint;
        float ground = TerrainSculpt.AverageInRect(nb.Terrain, lot.Buildable);
        var mapRect = _layout.MapRect(nb, lot, ground);

        if (lot.Size is < LotSizes.Min or > LotSizes.Max)
            issues.Add(new(LotIssueSeverity.Error, $"Lot size must be {LotSizes.Min}-{LotSizes.Max}."));
        if (sq.X < 0 || sq.Y < 0 || sq.Right > nb.WorldSize || sq.Bottom > nb.WorldSize)
            issues.Add(new(LotIssueSeverity.Error, "Lot is outside the terrain."));
        // The game positions a lot from its anchor; the thumbnail may run past the map's edge (Maxis lots do, e.g.
        // Magic Town 90 starts 25 px left of the map), but the anchor itself must be on the map.
        var (anchorX, anchorY) = _layout.LotLocation(nb, lot);
        if (anchorX < 0 || anchorY < 0 || anchorX >= MapProjection.MapWidth || anchorY >= MapProjection.MapHeight)
            issues.Add(new(LotIssueSeverity.Error, "The lot's map position is off the 800x600 map."));
        else if (!mapRect.Within(new RectF(0, 0, MapProjection.MapWidth, MapProjection.MapHeight)))
            issues.Add(new(LotIssueSeverity.Warning, "Thumbnail runs past the edge of the 800x600 map."));
        if (nb.Roads.Overlaps(lot.Buildable))
        {
            // A lot without a road strip (expansion maps) only touches the map's roads, which are drawn beside it;
            // the 11-tile road cells are wider than those roads, so an overlap there is only a warning. A lot with
            // road strips must keep the road's asphalt off its editable area (its outline on the game's map); a road
            // over its margins or reaching it with the grass verge only is what the game's own maps have.
            bool onEditable = !lot.NoRoadStrip && nb.Roads.Overlaps(lot.Editable, RoadNetwork.Verge);
            issues.Add(onEditable ? new(LotIssueSeverity.Error, "Lot overlaps a road.")
                                  : new(LotIssueSeverity.Warning, lot.NoRoadStrip ? "Lot overlaps a road." : "A road runs over the lot's margin."));
        }
        foreach (var other in nb.Lots)
        {
            if (other.Id == lot.Id || other.Id == ignore?.Id) continue;
            // The game's rule, as its maps show: the editable areas (the lot borders and thumbnails drawn on the map)
            // never overlap, while road strips and margins may (lots facing each other share the road).
            if (other.Editable.Intersects(lot.Editable))
            {
                issues.Add(new(LotIssueSeverity.Error, $"Overlaps lot {other.HouseId}."));
                continue;
            }
            // Thumbnail rectangles may overlap freely: the game draws the thumbnail with transparency outside the
            // lot's diamond and buildings, and hit-tests clicks against that alpha mask, so only the editable areas
            // matter.
        }
        if (WaterFraction(nb, lot.Buildable) > 0.02f)
            // Water on the map is only the picture; the lot is its own world (Old Town 10 sits over the river).
            issues.Add(new(LotIssueSeverity.Warning, "Has water: it continues into the lot as the game's water (editable area only; the ground there is levelled)."));
        // Magic Town's community lots need no road (the game reaches them without one).
        bool needsRoad = !(nb.Settings.Region == NeighbourhoodRegion.MagicTown && lot.Kind == LotKind.Community);
        foreach (var edge in needsRoad ? lot.RoadEdges : [])
        {
            float coverage = RoadCoverage(nb.Roads, Lot.StripRect(sq, edge, Lot.RoadStripDepth));
            if (coverage < 0.999f)
                issues.Add(new(edge == lot.RoadEdge ? LotIssueSeverity.Warning : LotIssueSeverity.Error,
                    $"Road covers only {coverage:P0} of the lot's {edge} road strip."));
        }
        if (lot.Editable.Width < 4 || lot.Editable.Height < 4)
            issues.Add(new(LotIssueSeverity.Error, "Too small for its road strips: no editable area left."));
        return new LotPlacement(lot, ground, mapRect, issues);
    }

    /// <summary>Fraction of the strip's tiles lying on road cells.</summary>
    public static float RoadCoverage(RoadNetwork roads, RectI strip)
    {
        if (strip.Width <= 0 || strip.Height <= 0) return 0;
        // Cells sit on whole tiles, so summing each road cell's overlap with the strip counts the same tiles as a
        // per-tile test, at a cost per cell instead of per tile (the snap calls this thousands of times a frame).
        var (cx0, cy0) = roads.CellAt(strip.X, strip.Y);
        var (cx1, cy1) = roads.CellAt(strip.Right - 1, strip.Bottom - 1);
        long hit = 0;
        for (int cy = cy0; cy <= cy1; cy++)
        for (int cx = cx0; cx <= cx1; cx++)
        {
            if (!roads.IsRoad(cx, cy)) continue;
            var c = roads.CellRect(cx, cy);
            int w = Math.Min(c.Right, strip.Right) - Math.Max(c.X, strip.X);
            int h = Math.Min(c.Bottom, strip.Bottom) - Math.Max(c.Y, strip.Y);
            if (w > 0 && h > 0) hit += (long)w * h;
        }
        return hit / (float)((long)strip.Width * strip.Height);
    }

    private static float WaterFraction(Neighbourhood nb, RectI r)
    {
        int n = 0, wet = 0;
        for (int z = r.Y; z <= r.Bottom; z += 2)
        for (int x = r.X; x <= r.Right; x += 2)
        {
            n++;
            if (nb.IsUnderwater(x, z)) wet++;
        }
        return n == 0 ? 0 : wet / (float)n;
    }

    /// <summary>Commits a placement into <paramref name="target"/>: flattens the ground, clears decorations, adds the lot if new.</summary>
    public static Lot Commit(Neighbourhood nb, LotPlacement p, Lot target)
    {
        var c = p.Candidate;
        target.TileX = c.TileX;
        target.TileY = c.TileY;
        target.RoadEdge = c.RoadEdge;
        target.ExtraRoadEdges = [.. c.ExtraRoadEdges];
        target.Size = c.Size;
        target.SideMargin = c.SideMargin;
        target.BackMargin = c.BackMargin;
        target.Margins = c.Margins is null ? null : [.. c.Margins];
        target.NoRoadStrip = c.NoRoadStrip;
        // The ground under the lot is kept as sculpted: the game fits it to its terrain rules (LotTerrain,
        // LotAltitude), and the lot panel's Match game / Level buttons change it on request.
        // A new lot starts empty: map trees and rocks under it go. Map props stay: they are only background art
        // (never part of the lot), and each one was placed on purpose.
        var clear = target.Footprint.Inflate(1);
        nb.Decorations.RemoveWhere(d => d.Kind != DecorationKind.Prop && clear.Contains(d.X, d.Z));
        if (!nb.Lots.Contains(target)) nb.Lots.Add(target);
        nb.MarkLotsChanged();
        return target;
    }
}
