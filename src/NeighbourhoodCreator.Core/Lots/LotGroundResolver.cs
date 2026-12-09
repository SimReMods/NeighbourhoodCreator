using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Core.Lots;

/// <summary>What a lot's ground comes out as in the game.</summary>
/// <param name="Global52">The lot's ground setting for the game (global 52; 0 = the game picks by house number).</param>
/// <param name="Swatch">The swatch the lot shows.</param>
/// <param name="Share">Fraction of the lot's editable ground painted with that swatch (1 = all of it).</param>
/// <param name="Others">The other swatches painted on the lot (they show as <paramref name="Swatch"/> in the game).</param>
public sealed record LotGroundResult(int Global52, int Swatch, float Share, IReadOnlyList<int> Others);

/// <summary>
/// A lot shows one swatch in the game: the swatch painted on most of its editable area. Its ground setting is 0 when
/// that is what the game would pick for the house number anyway, which keeps the game's own behaviour (and the
/// Seasons palette, which a set ground swatch switches off).
/// </summary>
public static class LotGroundResolver
{
    public static LotGroundResult Resolve(Neighbourhood nb, Lot lot)
    {
        var counts = Painted(nb, lot);
        float total = counts.Values.Sum();
        int dominant = counts.Count > 0 ? counts.MaxBy(kv => kv.Value).Key : GroundSwatches.GameDefault(lot.HouseId);
        int byHouse = GroundSwatches.GameDefault(lot.HouseId);
        int swatch = dominant, global52 = dominant == byHouse ? 0 : dominant;
        float share = total > 0 ? counts.GetValueOrDefault(swatch) / total : 1;
        var others = counts.Where(kv => kv.Key != swatch && kv.Value / MathF.Max(total, 1) > 0.05f).Select(kv => kv.Key).ToList();
        return new LotGroundResult(global52, swatch, share, others);
    }

    /// <summary>
    /// Painted weight per swatch over the lot's editable area, its grass and bare textures counted as one swatch
    /// (map-only materials do not count).
    /// </summary>
    private static Dictionary<int, float> Painted(Neighbourhood nb, Lot lot)
    {
        var e = lot.Editable;
        var m = nb.Materials;
        var counts = new Dictionary<int, float>();
        int i0 = (int)(e.X / m.Spacing), i1 = (int)((e.Right - 1) / m.Spacing);
        int j0 = (int)(e.Y / m.Spacing), j1 = (int)((e.Bottom - 1) / m.Spacing);
        for (int j = j0; j <= j1; j++)
        for (int i = i0; i <= i1; i++)
        {
            int ci = Math.Clamp(i, 0, m.Resolution - 1), cj = Math.Clamp(j, 0, m.Resolution - 1);
            for (int k = 0; k < TerrainMaterials.SwatchEnds; k++)
            {
                float w = m.Get(ci, cj, (TerrainMaterial)k);
                if (w <= 0) continue;
                int s = TerrainMaterials.Swatch((TerrainMaterial)k);
                counts[s] = counts.GetValueOrDefault(s) + w;
            }
        }
        return counts;
    }
}
