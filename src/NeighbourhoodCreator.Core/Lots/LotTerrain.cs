using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Core.Lots;

/// <summary>
/// The neighbourhood ground under a lot as the game will have it: heights above the lot's road at the game's
/// tile corners (<see cref="LotHeights"/>), fitted to the game's terrain limits (<see cref="LotAltitude"/>: lowest
/// ground at 0, the road on a terrace above it, gentle ramps, flat road strips and object tiles).
/// <see cref="FitToGame"/> and <see cref="Level"/> bring the editor's terrain in line.
/// </summary>
public static class LotTerrain
{
    /// <summary>Mean ground height over the lot's main road strip: the game lot's altitude 0.</summary>
    public static float RoadHeight(Neighbourhood nb, Lot lot)
    {
        var r = lot.RoadStrip;
        double sum = 0;
        int count = 0;
        for (int z = r.Y; z < r.Bottom; z++)
        for (int x = r.X; x < r.Right; x++)
        {
            sum += nb.Terrain.Sample(x + 0.5f, z + 0.5f);
            count++;
        }
        return count == 0 ? nb.Terrain.Sample(lot.TileX, lot.TileY) : (float)(sum / count);
    }

    /// <summary>Ground heights above the road at every game tile corner of the lot.</summary>
    public static LotHeights Heights(Neighbourhood nb, Lot lot)
    {
        float road = RoadHeight(nb, lot);
        var h = new LotHeights(lot.Size);
        for (int gx = 0; gx <= lot.Size; gx++)
        for (int gy = 0; gy <= lot.Size; gy++)
        {
            var w = GameLotMapping.CornerToWorld(lot, gx, gy);
            h.Corners[gx, gy] = nb.Terrain.Sample(w.X, w.Y) - road;
        }
        return h;
    }

    /// <summary>The game's altitude grid for the lot (without objects).</summary>
    public static byte[,] GameAltitude(Neighbourhood nb, Lot lot, out int road) =>
        LotAltitude.Fit(Heights(nb, lot), GameLotMapping.RoadEdges(lot), [], out road);

    /// <summary>How the lot's ground comes out in the game: its highest point above the road, and how far (in tiles)
    /// the game's limits move the ground from the editor's somewhere on the lot.</summary>
    public static (float Highest, float Adjusted) Summary(Neighbourhood nb, Lot lot)
    {
        var heights = Heights(nb, lot);
        var alt = LotAltitude.Fit(heights, GameLotMapping.RoadEdges(lot), [], out int road);
        float highest = 0, adjusted = 0;
        for (int gx = 0; gx <= lot.Size; gx++)
        for (int gy = 0; gy <= lot.Size; gy++)
        {
            float game = (alt[gx, gy] - road) / LotAltitude.StepsPerTile;
            highest = MathF.Max(highest, game);
            adjusted = MathF.Max(adjusted, MathF.Abs(game - heights.Corners[gx, gy]));
        }
        return (highest, adjusted);
    }

    /// <summary>Reshapes the editor's ground on the lot to what the game will show (road-level strips, terraces,
    /// slopes limited).</summary>
    public static void FitToGame(Neighbourhood nb, Lot lot) => FitToGame(nb, lot, nb.Terrain);

    /// <summary>As <see cref="FitToGame(Neighbourhood, Lot)"/>, written into <paramref name="target"/> (a copy of the
    /// terrain, for the game preview).</summary>
    public static void FitToGame(Neighbourhood nb, Lot lot, Heightfield target, IEnumerable<(int X, int Y)>? levelled = null) =>
        Apply(target, lot, Fit(nb, lot, levelled));

    /// <summary>The lot's ground as the game will have it: its altitude grid, the road's altitude in it, and the
    /// road's height on the map (to place the grid back on the map).</summary>
    public sealed record FittedGround(byte[,] Altitude, int RoadAltitude, float RoadHeight);

    public static FittedGround Fit(Neighbourhood nb, Lot lot, IEnumerable<(int X, int Y)>? levelled = null)
    {
        var alt = LotAltitude.Fit(Heights(nb, lot), GameLotMapping.RoadEdges(lot), levelled ?? [], out int roadAlt);
        return new FittedGround(alt, roadAlt, RoadHeight(nb, lot));
    }

    /// <summary>Writes a fitted lot ground into <paramref name="target"/>.</summary>
    public static void Apply(Heightfield target, Lot lot, FittedGround g) =>
        Apply(target, lot, (gx, gy) => g.RoadHeight + (Bilinear(g.Altitude, gx, gy) - g.RoadAltitude) / LotAltitude.StepsPerTile);

    /// <summary>Flattens the lot to its road's height.</summary>
    public static void Level(Neighbourhood nb, Lot lot)
    {
        float road = RoadHeight(nb, lot);
        Apply(nb.Terrain, lot, (_, _) => road);
    }

    private static void Apply(Heightfield hf, Lot lot, Func<float, float, float> height)
    {
        var fp = lot.Footprint;
        for (int j = (int)MathF.Ceiling(fp.Y / hf.Spacing); j <= (int)MathF.Floor(fp.Bottom / hf.Spacing); j++)
        for (int i = (int)MathF.Ceiling(fp.X / hf.Spacing); i <= (int)MathF.Floor(fp.Right / hf.Spacing); i++)
        {
            if (i < 0 || j < 0 || i > hf.Cells || j > hf.Cells) continue;
            float x = i * hf.Spacing, z = j * hf.Spacing;
            // Inverse of GameLotMapping.CornerToWorld.
            float gx = z - lot.TileY, gy = lot.TileX + lot.Size - x;
            hf[i, j] = height(gx, gy);
        }
        hf.MarkChanged();
    }

    private static float Bilinear(byte[,] g, float x, float y)
    {
        int n = g.GetLength(0) - 1;
        x = Math.Clamp(x, 0, n);
        y = Math.Clamp(y, 0, n);
        int x0 = Math.Min((int)x, n - 1), y0 = Math.Min((int)y, n - 1);
        float tx = x - x0, ty = y - y0;
        float a = g[x0, y0] + (g[x0 + 1, y0] - g[x0, y0]) * tx;
        float b = g[x0, y0 + 1] + (g[x0 + 1, y0 + 1] - g[x0, y0 + 1]) * tx;
        return a + (b - a) * ty;
    }
}
