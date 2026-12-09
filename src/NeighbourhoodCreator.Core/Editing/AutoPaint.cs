using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Core.Editing;

/// <summary>One-click material pass: grass variation, rock on steep slopes, sand along water, snow on peaks.</summary>
public static class AutoPaint
{
    public sealed record Options(
        bool GrassVariation = true,
        float RockSlope = 0.72f,
        float SandBand = 1.2f,
        float? SnowAbove = null,
        int Seed = 3);

    public static void Apply(Neighbourhood nb, Options o)
    {
        var hf = nb.Terrain;
        var splat = nb.Materials;
        float water = nb.Settings.WaterLevel;
        for (int j = 0; j < splat.Resolution; j++)
        for (int i = 0; i < splat.Resolution; i++)
        {
            float x = i * splat.Spacing, z = j * splat.Spacing;
            float h = hf.Sample(x, z);
            if (o.GrassVariation)
            {
                float n = Noise.Fbm(x * 0.012f, z * 0.012f, 4, o.Seed);
                float m = Noise.Fbm(x * 0.05f, z * 0.05f, 3, o.Seed + 9);
                splat.Blend(i, j, TerrainMaterial.DirtGrass, 1);
                splat.Blend(i, j, TerrainMaterial.DirtBare, MathX.SmoothStep(0.56f, 0.70f, n + 0.15f * (m - 0.5f)) * 0.7f);
                splat.Blend(i, j, TerrainMaterial.DirtGrass, MathX.SmoothStep(0.62f, 0.75f, 1 - n + 0.2f * (m - 0.5f)) * 0.7f);
            }
            float ny = hf.Normal(x, z).Y;
            float rock = MathX.SmoothStep(o.RockSlope + 0.12f, o.RockSlope - 0.05f, ny);
            if (rock > 0) splat.Blend(i, j, TerrainMaterial.Rock, rock);
            float sand = 1 - MathX.SmoothStep(water + o.SandBand * 0.5f, water + o.SandBand, h);
            if (sand > 0 && rock < 0.5f) splat.Blend(i, j, TerrainMaterial.SandBare, sand);
            if (o.SnowAbove is { } snow) splat.Blend(i, j, TerrainMaterial.SnowGrass, MathX.SmoothStep(snow, snow + 3, h));
        }
        splat.MarkChanged();

    }
}
