using System.Numerics;
using NeighbourhoodCreator.Core.Geometry;
using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Editor.Cameras;

/// <summary>Keys held this frame for flying: X = right, Y = up, Z = forward (each -1..1).</summary>
public readonly record struct FlyInput(Vector3 Move, bool Fast);

/// <summary>
/// Free-flying perspective camera: right-drag looks around, WASD/QE fly, middle-drag strafes,
/// the wheel dollies towards the cursor. Never goes below the terrain.
/// </summary>
public sealed class FreeCamera : ICamera
{
    public Vector3 Position { get; set; }
    /// <summary>Heading in radians; 0 looks along +X, increasing turns towards +Z (to the right).</summary>
    public float Yaw { get; set; }
    /// <summary>Elevation in radians; negative looks down.</summary>
    public float Pitch { get; set; }
    public float FieldOfView { get; set; } = 50 * MathF.PI / 180;
    /// <summary>Base flying speed in tiles per second.</summary>
    public float Speed { get; set; } = 80;

    private const float ClearanceAboveGround = 1.5f;
    private static readonly float IsoYaw = MathF.Atan2(MapProjection.ViewDirection.Z, MapProjection.ViewDirection.X);
    private static readonly float IsoPitch = MathF.Asin(MapProjection.ViewDirection.Y);

    public Vector3 Forward => new(MathF.Cos(Pitch) * MathF.Cos(Yaw), MathF.Sin(Pitch), MathF.Cos(Pitch) * MathF.Sin(Yaw));
    private Vector3 Right => Vector3.Normalize(Vector3.Cross(Forward, Vector3.UnitY));
    private Vector3 Up => Vector3.Cross(Right, Forward);

    public Matrix4x4 View(Neighbourhood nb) => Matrix4x4.CreateLookAt(Position, Position + Forward, Vector3.UnitY);

    public bool Orthographic => false;

    public Matrix4x4 ViewProjection(Neighbourhood nb, Vector2 viewport)
    {
        var view = View(nb);
        float far = nb.WorldSize * 3;
        var proj = Matrix4x4.CreatePerspectiveFieldOfView(FieldOfView, viewport.X / MathF.Max(viewport.Y, 1), 0.5f, far);
        return view * proj;
    }

    public void Fly(Neighbourhood nb, FlyInput input, float dt)
    {
        if (input.Move == Vector3.Zero) return;
        // Speed scales with height above the ground so close-up work stays precise.
        float height = MathF.Max(4, Position.Y - nb.Terrain.Sample(Position.X, Position.Z));
        float speed = Speed * Math.Clamp(height / 60, 0.25f, 4) * (input.Fast ? 4 : 1);
        var flatForward = Vector3.Normalize(new Vector3(Forward.X, 0, Forward.Z));
        var move = flatForward * input.Move.Z + Right * input.Move.X + Vector3.UnitY * input.Move.Y;
        Position += move * speed * dt;
        KeepAboveGround(nb);
    }

    public void Pan(Neighbourhood nb, Vector2 delta, Vector2 viewport)
    {
        float height = MathF.Max(4, Position.Y - nb.Terrain.Sample(Position.X, Position.Z));
        float k = height * 2 * MathF.Tan(FieldOfView / 2) / viewport.Y;
        Position += (-Right * delta.X + Up * delta.Y) * k;
        KeepAboveGround(nb);
    }

    public void Zoom(Neighbourhood nb, float wheel, Vector2 cursor, Vector2 viewport)
    {
        var ray = CameraMath.ScreenRay(ViewProjection(nb, viewport), cursor, viewport);
        var hit = nb.Terrain.Raycast(ray);
        float distance = hit is { } h ? Vector3.Distance(Position, h) : MathF.Max(20, Position.Y);
        // Each notch covers a fraction of the way to what is under the cursor.
        float step = Math.Clamp(distance * 0.15f, 1, 400) * wheel;
        if (hit is not null && step > distance - 3) step = distance - 3;
        Position += ray.Direction * step;
        KeepAboveGround(nb);
    }

    public void Rotate(Vector2 delta)
    {
        Yaw += delta.X * 0.0045f;
        Pitch = Math.Clamp(Pitch - delta.Y * 0.0045f, -1.55f, 1.55f);
    }

    public void Frame(Neighbourhood nb, Vector2 viewport)
    {
        float c = nb.WorldSize / 2;
        LookAt(nb, new Vector3(c, nb.Terrain.Sample(c, c), c), nb.WorldSize * 0.75f);
    }

    /// <summary>Looks at <paramref name="target"/> from the map's isometric direction, <paramref name="distance"/> tiles away.</summary>
    public void LookAt(Neighbourhood nb, Vector3 target, float distance)
    {
        Yaw = IsoYaw;
        Pitch = IsoPitch;
        Position = target - Forward * distance;
        KeepAboveGround(nb);
    }

    /// <summary>The terrain point at the centre of the view, if any.</summary>
    public Vector3? LookTarget(Neighbourhood nb) => nb.Terrain.Raycast(new Ray(Position, Forward));

    private void KeepAboveGround(Neighbourhood nb)
    {
        float ground = MathF.Max(nb.Terrain.Sample(Position.X, Position.Z), nb.Settings.WaterLevel);
        if (Position.Y < ground + ClearanceAboveGround) Position = Position with { Y = ground + ClearanceAboveGround };
    }
}
