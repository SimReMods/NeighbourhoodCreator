namespace NeighbourhoodCreator.Core.Lots;

/// <summary>
/// Terrain heights for a lot, in tiles above its road, at the lot's tile corners: <c>[gx, gy]</c> for gx, gy in
/// 0..Size (lot-local game coordinates, corner (gx, gy) is the min-x/min-y corner of tile (gx, gy)).
/// </summary>
public sealed class LotHeights
{
    public LotHeights(int size)
    {
        Size = size;
        Corners = new float[size + 1, size + 1];
    }

    public int Size { get; }
    public float[,] Corners { get; }
}

/// <summary>
/// The game's lot terrain: an altitude per tile corner, shared with the neighbouring tiles. Units: one step lifts the
/// tile point 2 px at view scale 0, where a tile is 16x8 px, i.e. 1/√24 ≈ 0.204 of a tile's height.
///
/// The game's own terrain tools allow 0..64 steps and 5 steps between neighbouring corners, but walls and floors need
/// level tiles, so a lot copied 1:1 from steep neighbourhood terrain cannot be built on. The neighbourhood's ground is
/// therefore tamed, the way the game's own lots are shaped:
/// <list type="bullet">
/// <item>scaled (not cut) so the whole lot spans at most <see cref="MaxRange"/> steps (~5 tiles), its lowest ground
/// at 0: ground below the road raises the road (on a terrace) instead of being cut off; steep ground is not scaled
/// further, the ramps below cut it down locally;</item>
/// <item>rounded to level terraces <see cref="Terrace"/> steps apart, so most tiles are flat and buildable;</item>
/// <item>joined by gentle ramps of at most <see cref="MaxStep"/> steps between neighbouring corners;</item>
/// <item>flat under objects: a tile is "on a slope" unless its four corners are equal, and most objects cannot stand
/// on a slope;</item>
/// <item>the road strips (and one row of the lot behind them) stay flat at the road's level, ramping down at most
/// <see cref="MaxStep"/> per tile to lower ground; the lot's outer edge follows the ground.</item>
/// </list>
/// </summary>
public static class LotAltitude
{
    /// <summary>The game's own ceiling (its terrain tools clamp to it).</summary>
    public const int Max = 64;
    /// <summary>Highest ground on a lot, in steps above the road.</summary>
    public const int MaxRange = 24;
    /// <summary>Height between terraces.</summary>
    public const int Terrace = 6;
    /// <summary>Steepest ramp: steps between neighbouring corners (the game allows 5).</summary>
    public const int MaxStep = 2;

    /// <summary>Altitude steps per tile of height (√24).</summary>
    public static readonly float StepsPerTile = MathF.Sqrt(24);

    /// <summary>
    /// The game altitude at every lot corner (<c>[vx, vy]</c>, 0..size) for <paramref name="heights"/>, with the rules
    /// above. <paramref name="objectTiles"/>: tiles holding objects (each 4-connected group is levelled to its lowest
    /// corner, so a multi-tile object's parts share one height).
    /// </summary>
    public static byte[,] Fit(LotHeights heights, IReadOnlyList<LotRoadEdge> roadEdges, IEnumerable<(int X, int Y)> objectTiles) =>
        Fit(heights, roadEdges, objectTiles, out _);

    /// <inheritdoc cref="Fit(LotHeights, IReadOnlyList{LotRoadEdge}, IEnumerable{ValueTuple{int, int}})"/>
    /// <param name="road">The road strips' altitude: the lot's lowest ground is 0, so ground below the road lifts
    /// the road above 0.</param>
    public static byte[,] Fit(LotHeights heights, IReadOnlyList<LotRoadEdge> roadEdges, IEnumerable<(int X, int Y)> objectTiles, out int road)
    {
        int n = heights.Size;
        var layout = new RoadLayout(n, roadEdges);
        var alt = new int[n + 1, n + 1];
        var strip = new bool[n + 1, n + 1];
        // Relief around the road (0): the lowest and highest ground off the strips.
        float lowest = 0, highest = 0;
        for (int vx = 0; vx <= n; vx++)
        for (int vy = 0; vy <= n; vy++)
        {
            strip[vx, vy] = TouchesStrip(layout, vx, vy);
            if (strip[vx, vy]) continue;
            float st = heights.Corners[vx, vy] * StepsPerTile;
            lowest = MathF.Min(lowest, st);
            highest = MathF.Max(highest, st);
        }
        // Scale the relief into MaxRange (slopes are not scaled: one cliff would shrink the whole lot to nothing; the
        // ramp pass below lowers what is too steep). The lowest ground becomes 0 and the road sits above it on a
        // terrace, so ground lowered below the road keeps its shape instead of being cut off at the road.
        float scale = highest - lowest > 0 ? MathF.Min(1, MaxRange / (highest - lowest)) : 1;
        road = Math.Min(MaxRange, (int)MathF.Round(-lowest * scale / Terrace) * Terrace);
        for (int vx = 0; vx <= n; vx++)
        for (int vy = 0; vy <= n; vy++)
        {
            float steps = road + heights.Corners[vx, vy] * StepsPerTile * scale;
            alt[vx, vy] = strip[vx, vy] ? road : Math.Clamp((int)MathF.Round(steps / Terrace) * Terrace, 0, MaxRange);
        }
        // Ramps down from the raised road: no corner further below a strip than MaxStep per tile allows.
        var floor = new int[n + 1, n + 1];
        if (road > 0)
        {
            for (int vx = 0; vx <= n; vx++)
            for (int vy = 0; vy <= n; vy++) floor[vx, vy] = strip[vx, vy] ? road : 0;
            for (bool more = true; more;)
            {
                more = false;
                for (int vx = 0; vx <= n; vx++)
                for (int vy = 0; vy <= n; vy++)
                {
                    int f = floor[vx, vy];
                    if (vx > 0) f = Math.Max(f, floor[vx - 1, vy] - MaxStep);
                    if (vy > 0) f = Math.Max(f, floor[vx, vy - 1] - MaxStep);
                    if (vx < n) f = Math.Max(f, floor[vx + 1, vy] - MaxStep);
                    if (vy < n) f = Math.Max(f, floor[vx, vy + 1] - MaxStep);
                    if (f > floor[vx, vy]) { floor[vx, vy] = f; more = true; }
                }
            }
            for (int vx = 0; vx <= n; vx++)
            for (int vy = 0; vy <= n; vy++) alt[vx, vy] = Math.Max(alt[vx, vy], floor[vx, vy]);
        }

        var groups = ObjectGroups(objectTiles, n);
        bool changed = true;
        for (int pass = 0; changed && pass < 4 * (n + Max); pass++)
        {
            changed = false;
            // Slope: lower a vertex until it is within MaxStep of each neighbour (only ever lowers, so it settles).
            for (int vx = 0; vx <= n; vx++)
            for (int vy = 0; vy <= n; vy++)
            {
                if (strip[vx, vy]) continue;
                int lim = alt[vx, vy];
                if (vx > 0) lim = Math.Min(lim, alt[vx - 1, vy] + MaxStep);
                if (vy > 0) lim = Math.Min(lim, alt[vx, vy - 1] + MaxStep);
                if (vx < n) lim = Math.Min(lim, alt[vx + 1, vy] + MaxStep);
                if (vy < n) lim = Math.Min(lim, alt[vx, vy + 1] + MaxStep);
                if (lim < alt[vx, vy]) { alt[vx, vy] = lim; changed = true; }
            }
            // Objects: level each group to its lowest corner (to the road's level if it touches a strip).
            foreach (var g in groups)
            {
                int low = int.MaxValue;
                bool onStrip = false;
                foreach (var (x, y) in g)
                    for (int k = 0; k < 4; k++)
                    {
                        low = Math.Min(low, alt[x + (k >> 1), y + (k & 1)]);
                        onStrip |= strip[x + (k >> 1), y + (k & 1)];
                    }
                if (onStrip) low = road;
                foreach (var (x, y) in g)
                    for (int k = 0; k < 4; k++)
                    {
                        ref int v = ref alt[x + (k >> 1), y + (k & 1)];
                        if (v != low) { v = low; changed = true; }
                    }
            }
        }

        var result = new byte[n + 1, n + 1];
        for (int vx = 0; vx <= n; vx++)
        for (int vy = 0; vy <= n; vy++)
            result[vx, vy] = (byte)alt[vx, vy];
        return result;
    }


    /// <summary>A corner touches a road strip (depth 0..10) or the lot row just behind it (11).</summary>
    private static bool TouchesStrip(RoadLayout layout, int vx, int vy)
    {
        for (int tx = vx - 1; tx <= vx; tx++)
        for (int ty = vy - 1; ty <= vy; ty++)
        {
            if (!layout.IsInside(tx, ty)) continue;
            foreach (var s in layout.Strips)
                if (s.Depth(tx, ty) <= RoadProfile.RowFirstLotTile) return true;
        }
        return false;
    }

    private static List<List<(int X, int Y)>> ObjectGroups(IEnumerable<(int X, int Y)> tiles, int n)
    {
        var left = new HashSet<(int, int)>(tiles.Where(t => t.X >= 0 && t.Y >= 0 && t.X < n && t.Y < n));
        var groups = new List<List<(int, int)>>();
        while (left.Count > 0)
        {
            var start = left.First();
            left.Remove(start);
            var g = new List<(int, int)> { start };
            for (int i = 0; i < g.Count; i++)
            {
                var (x, y) = g[i];
                foreach (var nb in new[] { (x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1) })
                    if (left.Remove(nb)) g.Add(nb);
            }
            groups.Add(g);
        }
        return groups;
    }
}
