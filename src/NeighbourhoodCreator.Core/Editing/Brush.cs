namespace NeighbourhoodCreator.Core.Editing;

/// <summary>Circular brush with a soft edge.</summary>
public sealed record Brush(float Radius, float Strength, float Hardness = 0.4f)
{
    /// <summary>Weight 1 at the centre fading to 0 at the radius; flat out to <see cref="Hardness"/> * radius.</summary>
    public float Weight(float distance)
    {
        if (distance >= Radius) return 0;
        float t = distance / Radius;
        if (t <= Hardness) return 1;
        float u = 1 - (t - Hardness) / (1 - Hardness);
        return u * u * (3 - 2 * u);
    }
}

internal static class MathX
{
    public static float SmoothStep(float a, float b, float x)
    {
        float t = Math.Clamp((x - a) / (b - a), 0, 1);
        return t * t * (3 - 2 * t);
    }

    public static float Lerp(float a, float b, float t) => a + (b - a) * t;

    public static float DistanceToSegment(float px, float pz, float ax, float az, float bx, float bz)
    {
        float abx = bx - ax, abz = bz - az;
        float len2 = abx * abx + abz * abz;
        float t = len2 < 1e-6f ? 0 : Math.Clamp(((px - ax) * abx + (pz - az) * abz) / len2, 0, 1);
        float dx = px - (ax + abx * t), dz = pz - (az + abz * t);
        return MathF.Sqrt(dx * dx + dz * dz);
    }
}
