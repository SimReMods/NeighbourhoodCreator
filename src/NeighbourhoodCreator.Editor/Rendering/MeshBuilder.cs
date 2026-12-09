using System.Numerics;

namespace NeighbourhoodCreator.Editor.Rendering;

/// <summary>Builds flat-shaded, vertex-coloured triangle lists (pos3, normal3, colour3) for decoration meshes.</summary>
public sealed class MeshBuilder
{
    private readonly List<float> _data = [];

    public float[] ToArray() => [.. _data];

    public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 color)
    {
        var n = Vector3.Normalize(Vector3.Cross(b - a, c - a));
        foreach (var p in new[] { a, b, c })
        {
            _data.Add(p.X); _data.Add(p.Y); _data.Add(p.Z);
            _data.Add(n.X); _data.Add(n.Y); _data.Add(n.Z);
            _data.Add(color.X); _data.Add(color.Y); _data.Add(color.Z);
        }
    }

    /// <summary>Cone (or frustum when topRadius &gt; 0) around +Y with a bottom cap.</summary>
    public void Cone(float baseY, float height, float radius, float topRadius, int segments, Vector3 color, Vector3? topColor = null)
    {
        var tc = topColor ?? color;
        for (int s = 0; s < segments; s++)
        {
            float a0 = s * MathF.Tau / segments, a1 = (s + 1) * MathF.Tau / segments;
            var b0 = new Vector3(MathF.Cos(a0) * radius, baseY, MathF.Sin(a0) * radius);
            var b1 = new Vector3(MathF.Cos(a1) * radius, baseY, MathF.Sin(a1) * radius);
            var t0 = new Vector3(MathF.Cos(a0) * topRadius, baseY + height, MathF.Sin(a0) * topRadius);
            var t1 = new Vector3(MathF.Cos(a1) * topRadius, baseY + height, MathF.Sin(a1) * topRadius);
            var mid = Vector3.Lerp(color, tc, 0.5f);
            if (topRadius <= 0) Triangle(b0, t0, b1, mid);
            else
            {
                Triangle(b0, t0, b1, mid);
                Triangle(b1, t0, t1, mid);
            }
            Triangle(b0, b1, new Vector3(0, baseY, 0), color * 0.7f);
        }
    }

    /// <summary>Low-poly blob (icosphere, 1 subdivision) with per-vertex jitter.</summary>
    public void Blob(Vector3 center, Vector3 radius, Vector3 color, int seed)
    {
        var (verts, faces) = Icosphere();
        var rng = new Random(seed);
        var jitter = verts.Select(_ => 0.85f + 0.3f * rng.NextSingle()).ToArray();
        foreach (var (i, j, k) in faces)
        {
            Vector3 P(int v) => center + verts[v] * radius * jitter[v];
            float shade = 0.9f + 0.2f * rng.NextSingle();
            Triangle(P(i), P(j), P(k), color * shade);
        }
    }

    private static (Vector3[] Verts, (int, int, int)[] Faces) Icosphere()
    {
        float t = (1 + MathF.Sqrt(5)) / 2;
        var v = new List<Vector3>
        {
            new(-1, t, 0), new(1, t, 0), new(-1, -t, 0), new(1, -t, 0), new(0, -1, t), new(0, 1, t),
            new(0, -1, -t), new(0, 1, -t), new(t, 0, -1), new(t, 0, 1), new(-t, 0, -1), new(-t, 0, 1),
        };
        var f = new List<(int, int, int)>
        {
            (0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6), (7, 1, 8),
            (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8), (3, 8, 9), (4, 9, 5), (2, 4, 11), (6, 2, 10), (8, 6, 7), (9, 8, 1),
        };
        // one subdivision
        var cache = new Dictionary<(int, int), int>();
        int Mid(int a, int b)
        {
            var key = a < b ? (a, b) : (b, a);
            if (cache.TryGetValue(key, out int m)) return m;
            v.Add(Vector3.Normalize((v[a] + v[b]) / 2));
            return cache[key] = v.Count - 1;
        }
        var f2 = new List<(int, int, int)>();
        foreach (var (a, b, c) in f)
        {
            int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
            f2.AddRange([(a, ab, ca), (b, bc, ab), (c, ca, bc), (ab, bc, ca)]);
        }
        return (v.Select(Vector3.Normalize).ToArray(), f2.ToArray());
    }
}
