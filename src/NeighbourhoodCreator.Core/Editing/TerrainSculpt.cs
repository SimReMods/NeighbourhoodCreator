using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Core.Editing;

public enum SculptMode { Raise, Lower, Smooth, Flatten, Noise }

/// <summary>Height brush operations. <paramref name="dt"/> scales the effect per frame.</summary>
public static class TerrainSculpt
{
    public static void Apply(Heightfield hf, SculptMode mode, Brush brush, float cx, float cz, float dt, float flattenTarget = 0)
    {
        var (i0, j0, i1, j1) = hf.VertexRange(cx, cz, brush.Radius);
        float rate = brush.Strength * dt;
        float[]? copy = mode == SculptMode.Smooth ? hf.Raw.ToArray() : null;

        for (int j = j0; j <= j1; j++)
        for (int i = i0; i <= i1; i++)
        {
            float x = i * hf.Spacing, z = j * hf.Spacing;
            float w = brush.Weight(MathF.Sqrt((x - cx) * (x - cx) + (z - cz) * (z - cz)));
            if (w <= 0) continue;
            float h = hf[i, j];
            h = mode switch
            {
                SculptMode.Raise => h + rate * 10 * w,
                SculptMode.Lower => h - rate * 10 * w,
                SculptMode.Flatten => MathX.Lerp(h, flattenTarget, Math.Clamp(rate * 4 * w, 0, 1)),
                SculptMode.Smooth => MathX.Lerp(h, Average(copy!, hf, i, j), Math.Clamp(rate * 4 * w, 0, 1)),
                SculptMode.Noise => h + (Noise.Value2(x * 0.15f, z * 0.15f) - 0.5f) * rate * 8 * w,
                _ => h,
            };
            hf[i, j] = h;
        }
        hf.MarkChanged();
    }

    /// <summary>Sets every vertex inside the rectangle to <paramref name="height"/>, blending over <paramref name="margin"/> tiles outside.</summary>
    public static void FlattenRect(Heightfield hf, Geometry.RectI rect, float height, float margin)
    {
        int i0 = Math.Max(0, (int)MathF.Floor((rect.X - margin) / hf.Spacing));
        int j0 = Math.Max(0, (int)MathF.Floor((rect.Y - margin) / hf.Spacing));
        int i1 = Math.Min(hf.Cells, (int)MathF.Ceiling((rect.Right + margin) / hf.Spacing));
        int j1 = Math.Min(hf.Cells, (int)MathF.Ceiling((rect.Bottom + margin) / hf.Spacing));
        for (int j = j0; j <= j1; j++)
        for (int i = i0; i <= i1; i++)
        {
            float x = i * hf.Spacing, z = j * hf.Spacing;
            float dx = MathF.Max(0, MathF.Max(rect.X - x, x - rect.Right));
            float dz = MathF.Max(0, MathF.Max(rect.Y - z, z - rect.Bottom));
            float d = MathF.Sqrt(dx * dx + dz * dz);
            float w = margin <= 0 ? (d <= 0 ? 1 : 0) : 1 - MathX.SmoothStep(0, margin, d);
            hf[i, j] = MathX.Lerp(hf[i, j], height, w);
        }
        hf.MarkChanged();
    }

    public static float AverageInRect(Heightfield hf, Geometry.RectI rect)
    {
        double sum = 0;
        int n = 0;
        float step = MathF.Max(hf.Spacing, MathF.Max(rect.Width, rect.Height) / 12f);
        for (float z = rect.Y; z <= rect.Bottom; z += step)
        for (float x = rect.X; x <= rect.Right; x += step)
        {
            sum += hf.Sample(x, z);
            n++;
        }
        return n == 0 ? 0 : (float)(sum / n);
    }

    private static float Average(float[] src, Heightfield hf, int i, int j)
    {
        float s = 0;
        int n = 0;
        for (int dj = -1; dj <= 1; dj++)
        for (int di = -1; di <= 1; di++)
        {
            int ii = Math.Clamp(i + di, 0, hf.Cells), jj = Math.Clamp(j + dj, 0, hf.Cells);
            s += src[hf.Index(ii, jj)];
            n++;
        }
        return s / n;
    }
}
