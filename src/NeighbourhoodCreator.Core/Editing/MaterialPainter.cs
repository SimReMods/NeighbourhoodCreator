using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Core.Editing;

public static class MaterialPainter
{
    /// <summary>
    /// Paints <paramref name="material"/> under the brush; with <paramref name="mask"/> (per texel, 0..1) only where
    /// the mask allows, e.g. <see cref="SlopeMask"/>.
    /// </summary>
    public static void Paint(SplatMap splat, TerrainMaterial material, Brush brush, float cx, float cz, float dt,
        Func<int, int, float>? mask = null)
    {
        int i0 = Math.Max(0, (int)MathF.Floor((cx - brush.Radius) / splat.Spacing));
        int j0 = Math.Max(0, (int)MathF.Floor((cz - brush.Radius) / splat.Spacing));
        int i1 = Math.Min(splat.Resolution - 1, (int)MathF.Ceiling((cx + brush.Radius) / splat.Spacing));
        int j1 = Math.Min(splat.Resolution - 1, (int)MathF.Ceiling((cz + brush.Radius) / splat.Spacing));
        for (int j = j0; j <= j1; j++)
        for (int i = i0; i <= i1; i++)
        {
            float x = i * splat.Spacing, z = j * splat.Spacing;
            float w = brush.Weight(MathF.Sqrt((x - cx) * (x - cx) + (z - cz) * (z - cz)));
            if (w > 0 && mask is not null) w *= mask(i, j);
            if (w > 0) splat.Blend(i, j, material, w * brush.Strength * dt * 6);
        }
        splat.MarkChanged(i0, j0, i1, j1);
    }

    /// <summary>
    /// 1 on ground steeper than <paramref name="degrees"/>, fading to 0 a few degrees below, as Auto paint finds
    /// slopes for rock.
    /// </summary>
    public static Func<int, int, float> SlopeMask(Neighbourhood nb, float degrees)
    {
        var hf = nb.Terrain;
        float spacing = nb.Materials.Spacing;
        float full = MathF.Cos(MathF.Min(89, degrees + 4) * MathF.PI / 180), none = MathF.Cos(MathF.Max(0, degrees - 4) * MathF.PI / 180);
        return (i, j) => MathX.SmoothStep(none, full, hf.Normal(i * spacing, j * spacing).Y);
    }

    /// <summary>The grass brush: within each swatch, grass grows (or wears bare) without changing the swatch.</summary>
    public static void PaintGrass(SplatMap splat, bool towardsGrass, Brush brush, float cx, float cz, float dt)
    {
        int i0 = Math.Max(0, (int)MathF.Floor((cx - brush.Radius) / splat.Spacing));
        int j0 = Math.Max(0, (int)MathF.Floor((cz - brush.Radius) / splat.Spacing));
        int i1 = Math.Min(splat.Resolution - 1, (int)MathF.Ceiling((cx + brush.Radius) / splat.Spacing));
        int j1 = Math.Min(splat.Resolution - 1, (int)MathF.Ceiling((cz + brush.Radius) / splat.Spacing));
        for (int j = j0; j <= j1; j++)
        for (int i = i0; i <= i1; i++)
        {
            float x = i * splat.Spacing, z = j * splat.Spacing;
            float w = brush.Weight(MathF.Sqrt((x - cx) * (x - cx) + (z - cz) * (z - cz)));
            if (w > 0) splat.ShiftGrass(i, j, towardsGrass, w * brush.Strength * dt * 6);
        }
        splat.MarkChanged(i0, j0, i1, j1);
    }

    /// <summary>Paints the material wherever <paramref name="mask"/> returns a weight above zero (whole map).</summary>
    public static void PaintWhere(SplatMap splat, TerrainMaterial material, Func<float, float, float> mask)
    {
        for (int j = 0; j < splat.Resolution; j++)
        for (int i = 0; i < splat.Resolution; i++)
        {
            float w = mask(i * splat.Spacing, j * splat.Spacing);
            if (w > 0) splat.Blend(i, j, material, w);
        }
        splat.MarkChanged();
    }
}
