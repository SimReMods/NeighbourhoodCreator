using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Core.Editing;

/// <summary>Carves river channels below the water level with sloped, sandy banks.</summary>
public static class RiverCarver
{
    /// <param name="Hardness">0..0.95: the shape across the river. Hard: a flat bed, walls rising sharply at the
    /// shore. Soft: a bowl under the water and banks easing into the land over up to three times the bank width.</param>
    public sealed record RiverProfile(float Width, float Depth = 3f, float BankWidth = 6f, bool SandyBanks = true, float Hardness = 0.4f);

    /// <summary>Carves a straight channel segment from (ax, az) to (bx, bz).</summary>
    public static void CarveSegment(Neighbourhood nb, float ax, float az, float bx, float bz, RiverProfile p)
    {
        var hf = nb.Terrain;
        float half = p.Width / 2;
        float hard = Math.Clamp(p.Hardness, 0, 0.95f);
        float bank = p.BankWidth * (1 + 2 * (1 - hard));
        float reach = half + bank;
        float bedHeight = nb.Settings.WaterLevel - p.Depth;
        float shore = nb.Settings.WaterLevel - 0.2f;

        int i0 = Math.Max(0, (int)MathF.Floor((MathF.Min(ax, bx) - reach) / hf.Spacing));
        int j0 = Math.Max(0, (int)MathF.Floor((MathF.Min(az, bz) - reach) / hf.Spacing));
        int i1 = Math.Min(hf.Cells, (int)MathF.Ceiling((MathF.Max(ax, bx) + reach) / hf.Spacing));
        int j1 = Math.Min(hf.Cells, (int)MathF.Ceiling((MathF.Max(az, bz) + reach) / hf.Spacing));

        for (int j = j0; j <= j1; j++)
        for (int i = i0; i <= i1; i++)
        {
            float x = i * hf.Spacing, z = j * hf.Spacing;
            float d = MathX.DistanceToSegment(x, z, ax, az, bx, bz);
            if (d > reach) continue;
            // Channel: bed in the middle, rising to just under the water at the edge, then the bank blends into land.
            float channel = MathX.Lerp(bedHeight, shore, MathX.SmoothStep(half * hard, half, d));
            float h = hf[i, j];
            // Bank: soft eases in (smoothstep); hard climbs right at the shore and levels off into the land.
            float t = Math.Clamp((d - half) / bank, 0, 1);
            float rise = MathX.Lerp(MathX.SmoothStep(0, 1, t), 1 - MathF.Pow(1 - t, 4), hard);
            float target = d <= half ? channel : MathX.Lerp(shore, h, rise);
            hf[i, j] = MathF.Min(h, target);
        }
        if (p.SandyBanks)
        {
            // The paint has its own (finer) grid.
            var m = nb.Materials;
            int mi0 = Math.Max(0, (int)MathF.Floor((MathF.Min(ax, bx) - reach) / m.Spacing));
            int mj0 = Math.Max(0, (int)MathF.Floor((MathF.Min(az, bz) - reach) / m.Spacing));
            int mi1 = Math.Min(m.Resolution - 1, (int)MathF.Ceiling((MathF.Max(ax, bx) + reach) / m.Spacing));
            int mj1 = Math.Min(m.Resolution - 1, (int)MathF.Ceiling((MathF.Max(az, bz) + reach) / m.Spacing));
            for (int j = mj0; j <= mj1; j++)
            for (int i = mi0; i <= mi1; i++)
            {
                float d = MathX.DistanceToSegment(i * m.Spacing, j * m.Spacing, ax, az, bx, bz);
                if (d > reach) continue;
                float sand = 1 - MathX.SmoothStep(half + bank * 0.3f, half + bank * 0.9f, d);
                m.Blend(i, j, TerrainMaterial.SandBare, sand * 0.8f);
            }
        }
        hf.MarkChanged();
        nb.Materials.MarkChanged();
    }

    /// <summary>Carves a polyline.</summary>
    public static void CarvePath(Neighbourhood nb, IReadOnlyList<System.Numerics.Vector2> points, RiverProfile p)
    {
        for (int k = 0; k + 1 < points.Count; k++)
            CarveSegment(nb, points[k].X, points[k].Y, points[k + 1].X, points[k + 1].Y, p);
    }
}
