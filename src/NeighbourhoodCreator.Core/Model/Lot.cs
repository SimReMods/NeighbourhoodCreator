using System.Text.Json.Serialization;
using NeighbourhoodCreator.Core.Geometry;

namespace NeighbourhoodCreator.Core.Model;

/// <summary>Edge of a lot, in world tile axes (Y = world Z), that faces its road.</summary>
public enum LotEdge : byte { MinX, MaxX, MinY, MaxY }

public enum LotKind : byte { Residential, Community }

/// <summary>
/// A lot on the neighbourhood map. Sims 1 lots are square (<see cref="Size"/> tiles, 4..64) and include an
/// 11-tile road strip along <see cref="RoadEdge"/> (sidewalk, curb, 7 road tiles, curb, sidewalk), which lines up
/// with one road cell of the map. Corner lots have strips on more edges (<see cref="ExtraRoadEdges"/>); the
/// mailbox, trash can and portals stay on the main edge. The thumbnail on the map shows only the editable area.
/// </summary>
public sealed class Lot
{
    public const int RoadStripDepth = 11;

    public Guid Id { get; init; } = Guid.NewGuid();
    public int HouseId { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public LotKind Kind { get; set; } = LotKind.Residential;
    /// <summary>World tile of the lot square's min corner.</summary>
    public int TileX { get; set; }
    public int TileY { get; set; }
    public int Size { get; set; } = 41;
    public LotEdge RoadEdge { get; set; } = LotEdge.MinY;
    /// <summary>Further edges with a road strip (corner lots: one or two more).</summary>
    public List<LotEdge> ExtraRoadEdges { get; set; } = [];
    /// <summary>Non-editable margin on the two sides perpendicular to the road.</summary>
    public int SideMargin { get; set; } = 2;
    /// <summary>Non-editable margin on the side opposite the road.</summary>
    public int BackMargin { get; set; } = 2;
    /// <summary>Which street name (1-based) the lot's address uses.</summary>
    public int StreetIndex { get; set; } = 1;

    /// <summary>
    /// Optional margins of the editable area, relative to the road edge: front, side (clockwise from the road edge),
    /// back, other side. Taken from the game's own houses (their margins vary per lot); null = SideMargin/BackMargin.
    /// The front entry only counts for a lot without a road strip.
    /// </summary>
    public int[]? Margins { get; set; }

    /// <summary>
    /// The lot has no road strip: the expansion maps' lots (Downtown, Vacation Island, Studio Town, Magic Town) are
    /// editable right up to their edge, and their roads are drawn on the map outside the lots.
    /// </summary>
    public bool NoRoadStrip { get; set; }

    /// <summary>World edges in clockwise order, for margins relative to the road edge.</summary>
    private static readonly LotEdge[] Clockwise = [LotEdge.MinY, LotEdge.MaxX, LotEdge.MaxY, LotEdge.MinX];

    /// <summary>Position of <paramref name="e"/> relative to <paramref name="road"/>: 0 front, 1 side, 2 back, 3 other side.</summary>
    public static int RelativeIndex(LotEdge e, LotEdge road) =>
        (Array.IndexOf(Clockwise, e) - Array.IndexOf(Clockwise, road) + 4) % 4;

    [JsonIgnore] public RectI Footprint => new(TileX, TileY, Size, Size);

    /// <summary>All edges with a road strip, the main one first.</summary>
    [JsonIgnore] public IEnumerable<LotEdge> RoadEdges => NoRoadStrip ? [] : ExtraRoadEdges.Where(e => e != RoadEdge).Distinct().Prepend(RoadEdge);

    /// <summary>The main road strip inside the lot (lines up with a road cell).</summary>
    [JsonIgnore] public RectI RoadStrip => StripRect(Footprint, RoadEdge, RoadStripDepth);

    /// <summary>Every road strip of the lot (one per road edge).</summary>
    [JsonIgnore] public IEnumerable<RectI> RoadStrips => RoadEdges.Select(e => StripRect(Footprint, e, RoadStripDepth));

    /// <summary>
    /// How deep the lot reaches onto its road from a road edge: its 11-tile road strip, or for a lot without one
    /// (the expansion maps) its front margin (e.g. Downtown's locked road and sidewalk).
    /// </summary>
    public int FrontDepth(LotEdge e) => NoRoadStrip ? EdgeInset(e) : RoadStripDepth;

    /// <summary>The lot without what lies on its roads: must stay clear of roads and other lots.</summary>
    [JsonIgnore] public RectI Buildable => Shrink(Footprint, e => RoadEdges.Contains(e) || (NoRoadStrip && e == RoadEdge) ? FrontDepth(e) : 0);

    /// <summary>The editable area (what the thumbnail shows).</summary>
    [JsonIgnore] public RectI Editable => Shrink(Footprint, e => EdgeInset(e));

    /// <summary>Tiles between the lot's outer edge and its editable area on one edge.</summary>
    public int EdgeInset(LotEdge e)
    {
        if (RoadEdges.Contains(e)) return RoadStripDepth;
        if (NoRoadStrip && Margins is null) return 0;
        int k = RelativeIndex(e, RoadEdge);
        if (Margins is { Length: 4 } m) return m[k];
        return k == 2 ? BackMargin : SideMargin;
    }

    public Lot Clone()
    {
        var c = (Lot)MemberwiseClone();
        c.ExtraRoadEdges = [.. ExtraRoadEdges];
        c.Margins = Margins is null ? null : [.. Margins];
        return c;
    }

    public static LotEdge Opposite(LotEdge e) => e switch
    {
        LotEdge.MinX => LotEdge.MaxX,
        LotEdge.MaxX => LotEdge.MinX,
        LotEdge.MinY => LotEdge.MaxY,
        _ => LotEdge.MinY,
    };

    public static RectI StripRect(RectI sq, LotEdge edge, int depth) => edge switch
    {
        LotEdge.MinX => sq with { Width = depth },
        LotEdge.MaxX => new RectI(sq.Right - depth, sq.Y, depth, sq.Height),
        LotEdge.MinY => sq with { Height = depth },
        _ => new RectI(sq.X, sq.Bottom - depth, sq.Width, depth),
    };

    private static RectI Shrink(RectI sq, Func<LotEdge, int> inset)
    {
        int x0 = inset(LotEdge.MinX), x1 = inset(LotEdge.MaxX), y0 = inset(LotEdge.MinY), y1 = inset(LotEdge.MaxY);
        return new RectI(sq.X + x0, sq.Y + y0, sq.Width - x0 - x1, sq.Height - y0 - y1);
    }
}

public static class LotSizes
{
    /// <summary>Sizes seen on shipped lots (main map uses 41-60).</summary>
    public static readonly int[] Presets = [20, 33, 41, 45, 47, 54, 60, 64];
    public const int Min = 20;
    public const int Max = 64;
}

/// <summary>
/// House numbers a region's map shows (one lot each). Old Town (the Unleashed home map) has 41: 1-10 and 50-80;
/// the original 1.0 map 1-11; Downtown 21-30; Vacation Island 40-48; Studio Town 81-89; Magic Town 90-98 (its screen
/// loops over 9 lots, so house 99 never gets a button).
/// </summary>
public static class HouseIdPool
{
    public static readonly int[] MainMap = [.. Enumerable.Range(1, 10), .. Enumerable.Range(50, 31)];

    public static int[] For(NeighbourhoodRegion region) => region switch
    {
        NeighbourhoodRegion.OldTown => MainMap,
        NeighbourhoodRegion.Main => [.. Enumerable.Range(1, 11)],
        NeighbourhoodRegion.Downtown => [.. Enumerable.Range(21, 10)],
        NeighbourhoodRegion.VacationIsland => [.. Enumerable.Range(40, 9)],
        NeighbourhoodRegion.StudioTown => [.. Enumerable.Range(81, 9)],
        _ => [.. Enumerable.Range(90, 9)],
    };

    public static int? NextFree(IEnumerable<Lot> lots, NeighbourhoodRegion region = NeighbourhoodRegion.OldTown)
    {
        var used = lots.Select(l => l.HouseId).ToHashSet();
        foreach (var id in For(region)) if (!used.Contains(id)) return id;
        return null;
    }
}
