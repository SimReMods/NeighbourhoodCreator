using System.Numerics;

namespace NeighbourhoodCreator.Core.Model;

/// <summary>
/// Which way the water flows at every terrain vertex, for the water's animation: downstream along each channel,
/// towards where the water leaves the map (the sea, a river mouth at the edge). Built from the distance through the
/// water to the map's edge: the flow follows that distance downhill, so it bends with the river. Its speed comes from
/// the channel's width: narrow rivers run, wide lakes and the open sea barely move. Water with no way to the edge (a
/// closed pond) stays still.
/// </summary>
public static class WaterFlow
{
    /// <summary>Flow per vertex (x, z), length 0..1 = fraction of the fastest flow.</summary>
    public static Vector2[] Compute(Heightfield hf, float waterLevel)
    {
        int n = hf.VertexCount;
        var water = new bool[n * n];
        for (int j = 0; j < n; j++)
        for (int i = 0; i < n; i++)
            water[j * n + i] = hf[i, j] < waterLevel - 0.05f;

        var toEdge = DistanceFromEdge(water, n);
        var shore = DistanceToShore(water, n);
        // Channel width near each point: the largest shore distance around it (a river's half width at its centre).
        var width = MaxFilter(shore, water, n, 4);

        var flow = new Vector2[n * n];
        for (int j = 0; j < n; j++)
        for (int i = 0; i < n; i++)
        {
            int k = j * n + i;
            if (!water[k] || float.IsInfinity(toEdge[k])) continue;
            float D(int x, int y) => x < 0 || y < 0 || x >= n || y >= n || !water[y * n + x] || float.IsInfinity(toEdge[y * n + x])
                ? toEdge[k] : toEdge[y * n + x];
            var g = new Vector2(D(i + 1, j) - D(i - 1, j), D(i, j + 1) - D(i, j - 1));
            if (g.LengthSquared() < 1e-6f) continue;
            float speed = Math.Clamp(3f / MathF.Max(width[k], 1), 0.08f, 1f);
            flow[k] = -Vector2.Normalize(g) * speed;
        }
        return Smooth(flow, water, n, 3);
    }

    /// <summary>Distance (in vertices) through the water from the nearest water vertex on the map's border.</summary>
    private static float[] DistanceFromEdge(bool[] water, int n)
    {
        var dist = new float[n * n];
        Array.Fill(dist, float.PositiveInfinity);
        var queue = new PriorityQueue<int, float>();
        for (int j = 0; j < n; j++)
        for (int i = 0; i < n; i++)
            if ((i == 0 || j == 0 || i == n - 1 || j == n - 1) && water[j * n + i])
            {
                dist[j * n + i] = 0;
                queue.Enqueue(j * n + i, 0);
            }
        ReadOnlySpan<(int Dx, int Dy, float W)> steps =
            [(1, 0, 1), (-1, 0, 1), (0, 1, 1), (0, -1, 1), (1, 1, 1.4142f), (-1, 1, 1.4142f), (1, -1, 1.4142f), (-1, -1, 1.4142f)];
        while (queue.TryDequeue(out int k, out float d))
        {
            if (d > dist[k]) continue;
            int i = k % n, j = k / n;
            foreach (var (dx, dy, w) in steps)
            {
                int x = i + dx, y = j + dy;
                if (x < 0 || y < 0 || x >= n || y >= n) continue;
                int m = y * n + x;
                if (!water[m] || d + w >= dist[m]) continue;
                dist[m] = d + w;
                queue.Enqueue(m, d + w);
            }
        }
        return dist;
    }

    /// <summary>Chamfer distance (in vertices) from each water vertex to the nearest dry one.</summary>
    private static float[] DistanceToShore(bool[] water, int n)
    {
        var d = new float[n * n];
        for (int k = 0; k < d.Length; k++) d[k] = water[k] ? 1e6f : 0;
        const float D1 = 1, D2 = 1.4142f;
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            ref float v = ref d[y * n + x];
            if (x > 0) v = MathF.Min(v, d[y * n + x - 1] + D1);
            if (y > 0) v = MathF.Min(v, d[(y - 1) * n + x] + D1);
            if (x > 0 && y > 0) v = MathF.Min(v, d[(y - 1) * n + x - 1] + D2);
            if (x < n - 1 && y > 0) v = MathF.Min(v, d[(y - 1) * n + x + 1] + D2);
        }
        for (int y = n - 1; y >= 0; y--)
        for (int x = n - 1; x >= 0; x--)
        {
            ref float v = ref d[y * n + x];
            if (x < n - 1) v = MathF.Min(v, d[y * n + x + 1] + D1);
            if (y < n - 1) v = MathF.Min(v, d[(y + 1) * n + x] + D1);
            if (x < n - 1 && y < n - 1) v = MathF.Min(v, d[(y + 1) * n + x + 1] + D2);
            if (x > 0 && y < n - 1) v = MathF.Min(v, d[(y + 1) * n + x - 1] + D2);
        }
        return d;
    }

    private static float[] MaxFilter(float[] f, bool[] water, int n, int r)
    {
        var tmp = new float[f.Length];
        var outp = new float[f.Length];
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float m = 0;
            for (int k = Math.Max(0, x - r); k <= Math.Min(n - 1, x + r); k++) m = MathF.Max(m, f[y * n + k]);
            tmp[y * n + x] = m;
        }
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float m = 0;
            for (int k = Math.Max(0, y - r); k <= Math.Min(n - 1, y + r); k++) m = MathF.Max(m, tmp[k * n + x]);
            outp[y * n + x] = water[y * n + x] ? m : 0;
        }
        return outp;
    }

    /// <summary>Box blur over water vertices only, so the flow curves smoothly through bends.</summary>
    private static Vector2[] Smooth(Vector2[] f, bool[] water, int n, int passes)
    {
        var a = f;
        for (int p = 0; p < passes; p++)
        {
            var b = new Vector2[a.Length];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int k = y * n + x;
                if (!water[k]) continue;
                Vector2 sum = Vector2.Zero;
                int count = 0;
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int xx = x + dx, yy = y + dy;
                    if (xx < 0 || yy < 0 || xx >= n || yy >= n || !water[yy * n + xx]) continue;
                    sum += a[yy * n + xx];
                    count++;
                }
                b[k] = sum / count;
            }
            a = b;
        }
        return a;
    }
}
