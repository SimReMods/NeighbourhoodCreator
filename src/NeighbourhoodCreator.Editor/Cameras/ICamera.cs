using System.Numerics;
using NeighbourhoodCreator.Core.Geometry;
using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Editor.Cameras;

/// <summary>A camera produces a world → NDC matrix for a viewport (window points).</summary>
public interface ICamera
{
    Matrix4x4 ViewProjection(Neighbourhood nb, Vector2 viewport);

    /// <summary>
    /// The rigid world → eye part of <see cref="ViewProjection"/>: where the camera is and which way it looks
    /// (the gizmo needs the two halves apart).
    /// </summary>
    Matrix4x4 View(Neighbourhood nb);

    /// <summary>True for a parallel projection (the map view), false for perspective.</summary>
    bool Orthographic { get; }

    void Pan(Neighbourhood nb, Vector2 deltaPoints, Vector2 viewport);
    void Zoom(Neighbourhood nb, float wheel, Vector2 cursor, Vector2 viewport);
    void Rotate(Vector2 deltaPoints) { }
    void Frame(Neighbourhood nb, Vector2 viewport);
}

public static class CameraMath
{
    public static Ray ScreenRay(Matrix4x4 viewProjection, Vector2 cursor, Vector2 viewport)
    {
        Matrix4x4.Invert(viewProjection, out var inv);
        var ndc = new Vector2(cursor.X / viewport.X * 2 - 1, 1 - cursor.Y / viewport.Y * 2);
        return Ray.FromNdc(ndc, inv);
    }

    /// <summary>World → window point, or null when behind the camera.</summary>
    public static Vector2? WorldToScreen(Matrix4x4 viewProjection, Vector3 p, Vector2 viewport)
    {
        var c = Vector4.Transform(new Vector4(p, 1), viewProjection);
        if (c.W <= 1e-5f) return null;
        var ndc = new Vector2(c.X / c.W, c.Y / c.W);
        return new Vector2((ndc.X + 1) / 2 * viewport.X, (1 - ndc.Y) / 2 * viewport.Y);
    }

    public static (float Min, float Max) DepthRange(Neighbourhood nb)
    {
        var (lo, hi) = nb.Terrain.Range();
        return MapProjection.DepthRange(new Vector3(-20, MathF.Min(lo, nb.Settings.WaterLevel) - 20, -20),
            new Vector3(nb.WorldSize + 20, hi + 60, nb.WorldSize + 20));
    }
}
