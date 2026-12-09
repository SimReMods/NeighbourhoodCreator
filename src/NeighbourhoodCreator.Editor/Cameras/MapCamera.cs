using System.Numerics;
using NeighbourhoodCreator.Core.Geometry;
using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Editor.Cameras;

/// <summary>
/// The in-game map projection with pan and zoom. At <see cref="Scale"/> 1 one map pixel is one window point,
/// so the 800x600 frame is exactly what the game shows.
/// </summary>
public sealed class MapCamera : ICamera
{
    /// <summary>Map pixel shown at the viewport centre.</summary>
    public Vector2 Center { get; set; } = new(400, 300);
    /// <summary>Window points per map pixel.</summary>
    public float Scale { get; set; } = 1;

    public Matrix4x4 ViewProjection(Neighbourhood nb, Vector2 viewport)
    {
        var (dmin, dmax) = CameraMath.DepthRange(nb);
        var map = nb.Projection.ViewProjection(dmin, dmax);
        float sx = 400 * Scale * 2 / viewport.X, sy = 300 * Scale * 2 / viewport.Y;
        var post = Matrix4x4.CreateScale(sx, sy, 1) *
                   Matrix4x4.CreateTranslation((400 - Center.X) * Scale * 2 / viewport.X, (Center.Y - 300) * Scale * 2 / viewport.Y, 0);
        return map * post;
    }

    /// <summary>Looks along the map's view direction; any eye on that line will do, as the projection is parallel.</summary>
    public Matrix4x4 View(Neighbourhood nb)
    {
        var target = new Vector3(nb.WorldSize / 2f, 0, nb.WorldSize / 2f);
        return Matrix4x4.CreateLookAt(target - MapProjection.ViewDirection * nb.WorldSize, target, Vector3.UnitY);
    }

    public bool Orthographic => true;

    public Vector2 ScreenToMap(Vector2 p, Vector2 viewport) => Center + (p - viewport / 2) / Scale;
    public Vector2 MapToScreen(Vector2 m, Vector2 viewport) => viewport / 2 + (m - Center) * Scale;

    public void Pan(Neighbourhood nb, Vector2 delta, Vector2 viewport) => Center -= delta / Scale;

    public void Zoom(Neighbourhood nb, float wheel, Vector2 cursor, Vector2 viewport)
    {
        var before = ScreenToMap(cursor, viewport);
        Scale = Math.Clamp(Scale * MathF.Pow(1.15f, wheel), 0.25f, 12f);
        Center += before - ScreenToMap(cursor, viewport);
    }

    /// <summary>Space covered by the top banner and the bottom control panel (points); framing keeps the map between them.</summary>
    public float TopInset { get; set; } = 90;
    public float BottomInset { get; set; } = 200;

    public void Frame(Neighbourhood nb, Vector2 viewport)
    {
        float freeH = MathF.Max(200, viewport.Y - TopInset - BottomInset);
        Scale = MathF.Min((viewport.X - 40) / 820f, (freeH - 10) / 620f);
        float freeCenterY = TopInset + freeH / 2;
        Center = new Vector2(400, 300 + (viewport.Y / 2 - freeCenterY) / Scale);
    }

    /// <summary>Centres the view on a map pixel, keeping the zoom.</summary>
    public void LookAt(Vector2 mapPx, Vector2 viewport)
    {
        float freeCenterY = TopInset + MathF.Max(200, viewport.Y - TopInset - BottomInset) / 2;
        Center = mapPx + new Vector2(0, (viewport.Y / 2 - freeCenterY) / Scale);
    }

    /// <summary>Map pixel at the centre of the area between the banner and the panel.</summary>
    public Vector2 VisibleCenter(Vector2 viewport)
    {
        float freeCenterY = TopInset + MathF.Max(200, viewport.Y - TopInset - BottomInset) / 2;
        return ScreenToMap(new Vector2(viewport.X / 2, freeCenterY), viewport);
    }
}
