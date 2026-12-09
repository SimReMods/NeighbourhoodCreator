using System.Numerics;
using NeighbourhoodCreator.Core.Geometry;

namespace NeighbourhoodCreator.Core.Model;

/// <summary>
/// Regular grid of terrain heights. Vertex (i, j) sits at world (i * Spacing, j * Spacing).
/// Heights are in tile units (same unit as X/Z).
/// </summary>
public sealed class Heightfield
{
    public int Cells { get; }
    public float Spacing { get; }
    public int VertexCount => Cells + 1;
    public float WorldSize => Cells * Spacing;

    private readonly float[] _heights;

    /// <summary>Incremented on every modification; renderers compare it to decide when to re-upload.</summary>
    public int Version { get; private set; }

    public Heightfield(int cells, float spacing, float initialHeight = 0)
    {
        Cells = cells;
        Spacing = spacing;
        _heights = new float[VertexCount * VertexCount];
        Array.Fill(_heights, initialHeight);
    }

    public Span<float> Raw => _heights;

    public float this[int i, int j]
    {
        get => _heights[Index(Math.Clamp(i, 0, Cells), Math.Clamp(j, 0, Cells))];
        set => _heights[Index(i, j)] = value;
    }

    public int Index(int i, int j) => j * VertexCount + i;

    public void MarkChanged() => Version++;

    /// <summary>Bilinear height at world (x, z).</summary>
    public float Sample(float x, float z)
    {
        float fx = Math.Clamp(x / Spacing, 0, Cells - 1e-4f);
        float fz = Math.Clamp(z / Spacing, 0, Cells - 1e-4f);
        int i = (int)fx, j = (int)fz;
        float tx = fx - i, tz = fz - j;
        float h00 = this[i, j], h10 = this[i + 1, j], h01 = this[i, j + 1], h11 = this[i + 1, j + 1];
        return Lerp(Lerp(h00, h10, tx), Lerp(h01, h11, tx), tz);
    }

    public Vector3 Normal(float x, float z)
    {
        float e = Spacing;
        float hl = Sample(x - e, z), hr = Sample(x + e, z), hd = Sample(x, z - e), hu = Sample(x, z + e);
        return Vector3.Normalize(new Vector3(hl - hr, 2 * e, hd - hu));
    }

    /// <summary>Vertex index range covering a world-space circle (clamped).</summary>
    public (int I0, int J0, int I1, int J1) VertexRange(float cx, float cz, float radius)
    {
        int i0 = Math.Max(0, (int)MathF.Floor((cx - radius) / Spacing));
        int j0 = Math.Max(0, (int)MathF.Floor((cz - radius) / Spacing));
        int i1 = Math.Min(Cells, (int)MathF.Ceiling((cx + radius) / Spacing));
        int j1 = Math.Min(Cells, (int)MathF.Ceiling((cz + radius) / Spacing));
        return (i0, j0, i1, j1);
    }

    public (float Min, float Max) Range()
    {
        float lo = float.MaxValue, hi = float.MinValue;
        foreach (var h in _heights) { lo = MathF.Min(lo, h); hi = MathF.Max(hi, h); }
        return (lo, hi);
    }

    /// <summary>Ray march against the surface. Returns the hit point or null.</summary>
    public Vector3? Raycast(Ray ray, float maxDistance = 5000)
    {
        float step = Spacing * 0.5f;
        float prevT = 0;
        bool prevAbove = ray.Origin.Y > Sample(ray.Origin.X, ray.Origin.Z);
        for (float t = step; t < maxDistance; t += step)
        {
            var p = ray.At(t);
            bool inside = p.X >= 0 && p.Z >= 0 && p.X <= WorldSize && p.Z <= WorldSize;
            bool above = p.Y > Sample(p.X, p.Z);
            if (inside && prevAbove && !above)
            {
                float lo = prevT, hi = t;
                for (int k = 0; k < 16; k++)
                {
                    float mid = (lo + hi) / 2;
                    var m = ray.At(mid);
                    if (m.Y > Sample(m.X, m.Z)) lo = mid; else hi = mid;
                }
                return ray.At(hi);
            }
            prevAbove = above;
            prevT = t;
        }
        return null;
    }

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;
}
