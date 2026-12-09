using System.Numerics;
using Hexa.NET.ImGui;
using Hexa.NET.ImGuizmo;
using NeighbourhoodCreator.Editor.Cameras;
using NeighbourhoodCreator.Core.Editing;
using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Editor.Tools;

/// <summary>
/// Handles on the selected map prop: arrows to move it in straight lines, across or up and down (its height stays
/// put while it moves across; its lift above the ground follows), a square to move it across freely, rings to turn it
/// (green), X (red) and Z (blue) axes (Euler angles), and two dots to scale it (always uniformly).
/// Shift snaps what the drag changes to whole tiles, half-tile heights, 15° or steps of 0.1. While a drag changes
/// the height, an angle or the scale, a small label by the cursor shows the new value. One undo step per drag.
/// <para>
/// The arrows, the square and the rings are ImGuizmo's, as two gizmos: with all three move arrows in one, ImGuizmo
/// adds a screen-space move handle at the centre, so the up arrow is a gizmo of its own. ImGuizmo's uniform scale
/// always draws a white ring at the centre, so the scale dots are drawn and dragged here. ImGuizmo's own text is
/// hidden: it shows values relative to the drag's start.
/// </para>
/// </summary>
public sealed class PropGizmo
{
    private const ImGuizmoOperation AcrossAndRings = ImGuizmoOperation.TranslateX | ImGuizmoOperation.TranslateZ |
                                                     ImGuizmoOperation.RotateX | ImGuizmoOperation.RotateY | ImGuizmoOperation.RotateZ;
    private const float MinScale = 0.3f, MaxScale = 3f, AngleStep = MathF.PI / 12, ScaleStep = 0.1f, LiftStep = 0.5f;
    /// <summary>ImGuizmo's gizmo size in clip space (its default): the arrows' length, which the scale dots follow.</summary>
    private const float GizmoSize = 0.1f;
    /// <summary>How far out the scale dots sit (in arrow lengths: beyond the arrows and the rings), and their radius.</summary>
    private const float DotReach = 1.5f, DotRadius = 7f;

    // During a drag: the prop as it was when the drag began, and as ImGuizmo moves it before snapping (ImGuizmo turns
    // in small steps per frame, so it must keep working on the unsnapped prop).
    private Decoration? _start, _raw;
    // Dragging a scale dot: the dot's direction on screen from the centre, and the mouse's distance along it at the start.
    private (Vector2 Dir, float From)? _scaling;
    // A ring grabbed where ImGuizmo would not take it (it only lets the half facing the camera be grabbed, though it
    // draws whole rings): the world axis, the rotation and the cursor's direction from the centre when it began.
    private (Vector3 Axis, Matrix4x4 From, Vector3 Start)? _turning;
    private const float RingFactor = 1.2f;   // ImGuizmo draws its rings at 1.2 x the arrow length
    private bool _styled;

    /// <summary>The cursor is over a handle or one is being dragged: the 3D view's own mouse handling stays out.</summary>
    public bool HasMouse { get; private set; }

    /// <summary>
    /// The gizmo's circle on screen (its centre and the reach of its rings and dots), or null when hidden: a click
    /// inside it that ImGuizmo did not take must not fall through to the map (ImGuizmo's hit tests are not exact for
    /// the map's skewed projection, and a miss would deselect the prop).
    /// </summary>
    public (Vector2 Centre, float Radius)? Area { get; private set; }

    /// <summary>No handles this frame (another tool, or the prop is being turned or grabbed with the keys).</summary>
    public void Hide()
    {
        HasMouse = false;
        Area = null;
        _start = _raw = null;
        _scaling = null;
        _turning = null;
    }

    /// <summary>Shows and applies the handles for the selected prop, if any; call during the UI pass.</summary>
    public void Draw(ToolContext c, ICamera camera, Vector2 viewport, Matrix4x4 viewProjection)
    {
        int index = c.Selection.PropIndex(c.Nb);
        if (index < 0)
        {
            Hide();
            return;
        }
        if (!_styled) Style();
        var d = c.Nb.Decorations.Items[index];
        var shown = _raw ?? d;
        var origin = new Vector3(shown.X, MapPropPlacer.BaseHeight(c.Nb, shown), shown.Z);
        var view = camera.View(c.Nb);
        Matrix4x4.Invert(view, out var eyeToWorld);
        var screen = new Screen(viewProjection, viewport, new Vector3(eyeToWorld.M11, eyeToWorld.M12, eyeToWorld.M13));
        Area = (screen.Point(origin), screen.ArrowLength(origin) * MathF.Max(DotReach, 1.2f) * 1.1f);
        if (_scaling is { } scaling)
        {
            DragScale(c, d, scaling, screen.Point(origin));
            return;
        }
        float ring = screen.ArrowLength(origin) * RingFactor;
        if (_turning is { } turning)
        {
            DrawRing(screen, origin, turning.Axis, ring);
            DragRing(c, d, turning, origin, viewProjection, viewport);
            return;
        }

        var projection = eyeToWorld * viewProjection;
        var model = Matrix4x4.CreateScale(shown.Scale) * shown.Orientation * Matrix4x4.CreateTranslation(origin);

        // Under the editor's panels: drawn on the background list, and not taking the mouse while it is over a panel
        // (unless a handle is already being dragged).
        ImGuizmo.SetDrawlist(ImGui.GetBackgroundDrawList());
        // (ImGui's own WantCaptureMouse also counts the gizmo's full-screen window, so test the panels' strips.)
        var (top, bottom) = UI.EditorUi.Insets;
        var mouse = ImGui.GetIO().MousePos;
        bool overPanel = mouse.Y < top || mouse.Y > viewport.Y - bottom;
        ImGuizmo.Enable(!overPanel || ImGuizmo.IsUsingAny());
        // ImGuizmo only takes the mouse while the window under it is the one it draws into, and the background list
        // belongs to none: over the map, any window under the cursor (lot labels, overlays) would block it in places.
        // So whatever is under the cursor there counts as the gizmo's own window.
        if (!overPanel) UseHoveredWindow();
        ImGuizmo.SetOrthographic(camera.Orthographic);
        ImGuizmo.SetRect(0, 0, viewport.X, viewport.Y);
        ImGuizmo.SetID(0);
        bool changed = ImGuizmo.Manipulate(ref view, ref projection, AcrossAndRings, ImGuizmoMode.World, ref model);
        bool over = ImGuizmo.IsOver();
        ImGuizmo.SetID(1);
        changed |= ImGuizmo.Manipulate(ref view, ref projection, ImGuizmoOperation.TranslateY, ImGuizmoMode.World, ref model);
        over |= ImGuizmo.IsOver();

        if (!ImGuizmo.IsUsingAny())
        {
            _start = _raw = null;
            // The rings' far halves (and anything ImGuizmo missed): grabbed here instead.
            var ringAxis = over || overPanel ? (Vector3?)null : RingUnderCursor(screen, origin, ring);
            if (ringAxis is { } hovered) DrawRing(screen, origin, hovered, ring);   // ImGuizmo only lights its front half
            if (ringAxis is { } axis && ImGui.IsMouseClicked(ImGuiMouseButton.Left) &&
                OnRingPlane(origin, axis, viewProjection, viewport) is { } hit)
            {
                c.Document.BeginEdit("Rotate prop");
                _start = d;
                _turning = (axis, d.Orientation, hit - origin);
            }
            HasMouse = over | ringAxis is not null | ScaleDots(c, d, screen, origin, enabled: !overPanel, blocked: over || ringAxis is not null);
            return;
        }
        HasMouse = true;
        if (_start is null)
        {
            c.Document.BeginEdit("Transform prop");
            _start = d;
        }
        if (changed) Apply(c, shown, model);
        if (_raw is { } raw && Label(c.Nb, _start.Value, raw, c.Nb.Decorations.Items[c.Selection.PropIndex(c.Nb)]) is { } text)
            DrawLabel(text);
    }

    /// <summary>Takes ImGuizmo's moved or turned matrix back into the prop (snapped with Shift).</summary>
    private void Apply(ToolContext c, Decoration shown, Matrix4x4 model)
    {
        float max = c.Nb.WorldSize - 0.01f;
        var raw = Turned(shown with { X = Math.Clamp(model.M41, 0, max), Z = Math.Clamp(model.M43, 0, max) }, model);
        _raw = raw with { Lift = model.M42 - MapPropPlacer.BaseHeight(c.Nb, raw.X, raw.Z) };
        // Height: the arrows move the prop in straight lines, so it keeps its height in the world (its lift above the
        // ground changes under it); only the up arrow changes the height. Shift snaps a height change to half tiles.
        float y = model.M42;
        if (ImGui.GetIO().KeyShift)
        {
            raw = Snap(raw, _start!.Value);
            float startY = MapPropPlacer.BaseHeight(c.Nb, _start.Value);
            if (Moved(y, startY)) y = startY + MathF.Round((y - startY) / LiftStep) * LiftStep;
        }
        c.Selection.UpdateProp(c.Nb, raw with { Lift = y - MapPropPlacer.BaseHeight(c.Nb, raw.X, raw.Z) });
    }

    /// <summary>
    /// Reads the prop's Euler angles back out of ImGuizmo's turned matrix (the rings turn about the map's X, Y and Z
    /// axes; the angles are the same Z, X, Y order as <see cref="Decoration.Orientation"/>).
    /// </summary>
    private static Decoration Turned(Decoration d, Matrix4x4 model)
    {
        Vector3 Axis(float x, float y, float z) => Vector3.Normalize(new Vector3(x, y, z));
        Vector3 ax = Axis(model.M11, model.M12, model.M13), ay = Axis(model.M21, model.M22, model.M23), az = Axis(model.M31, model.M32, model.M33);
        var rotation = new Matrix4x4(ax.X, ax.Y, ax.Z, 0, ay.X, ay.Y, ay.Z, 0, az.X, az.Y, az.Z, 0, 0, 0, 0, 1);
        if (MathF.Abs(Vector3.Dot(Vector3.Transform(Vector3.UnitY, rotation), Vector3.Transform(Vector3.UnitY, d.Orientation)) - 1) < 1e-7f &&
            MathF.Abs(Vector3.Dot(Vector3.Transform(Vector3.UnitX, rotation), Vector3.Transform(Vector3.UnitX, d.Orientation)) - 1) < 1e-7f)
            return d;   // not turned this frame (keep the exact angles)
        var (x, turn, z) = Decoration.FromOrientation(rotation);
        return d with { RotationX = x, Rotation = Wrap(turn), RotationZ = z };
    }

    /// <summary>
    /// The two scale dots, out along the prop's own X and Z axes; a click on one starts scaling. Greyed out like
    /// ImGuizmo's handles while not <paramref name="enabled"/> (the cursor is over a panel), and not hovered while
    /// <paramref name="blocked"/> (ImGuizmo has the cursor). Returns whether one is hovered.
    /// </summary>
    private bool ScaleDots(ToolContext c, Decoration d, Screen screen, Vector3 origin, bool enabled, bool blocked)
    {
        var centre = screen.Point(origin);
        float reach = screen.ArrowLength(origin) * DotReach;
        float cos = MathF.Cos(d.Rotation), sin = MathF.Sin(d.Rotation);
        var list = ImGui.GetBackgroundDrawList();
        var mouse = ImGui.GetIO().MousePos;
        var colours = ImGuizmo.GetStyle().Colors;
        bool hovered = false;
        foreach (var (axis, colour) in new[] { (new Vector3(cos, 0, sin), ImGuizmoColor.DirectionX), (new Vector3(-sin, 0, cos), ImGuizmoColor.DirectionZ) })
        {
            var dot = screen.Point(origin + axis * reach);
            bool over = enabled && !blocked && !hovered && Vector2.Distance(mouse, dot) <= DotRadius + 3f;
            var shade = !enabled ? ImGuizmoColor.Inactive : over ? ImGuizmoColor.Selection : colour;
            list.AddCircleFilled(dot, DotRadius, ImGui.ColorConvertFloat4ToU32(colours[(int)shade]));
            if (!over) continue;
            hovered = true;
            if (!ImGui.IsMouseClicked(ImGuiMouseButton.Left) || Vector2.Distance(dot, centre) < 1f) continue;
            var dir = Vector2.Normalize(dot - centre);
            _scaling = (dir, MathF.Max(Vector2.Dot(mouse - centre, dir), 1f));
            _start = d;
            c.Document.BeginEdit("Scale prop");
        }
        return hovered;
    }

    /// <summary>A scale dot being dragged: the scale follows the mouse's distance from the centre along the dot's axis.</summary>
    private void DragScale(ToolContext c, Decoration d, (Vector2 Dir, float From) s, Vector2 centre)
    {
        HasMouse = true;
        if (!ImGui.IsMouseDown(ImGuiMouseButton.Left))
        {
            _scaling = null;
            _start = null;
            return;
        }
        float along = MathF.Max(Vector2.Dot(ImGui.GetIO().MousePos - centre, s.Dir), 0f);
        float scale = Math.Clamp(_start!.Value.Scale * along / s.From, MinScale, MaxScale);
        if (ImGui.GetIO().KeyShift) scale = Math.Clamp(MathF.Round(scale / ScaleStep) * ScaleStep, MinScale, MaxScale);
        if (scale != d.Scale) c.Selection.UpdateProp(c.Nb, d with { Scale = scale });

        var list = ImGui.GetBackgroundDrawList();
        var colours = ImGuizmo.GetStyle().Colors;
        var dot = centre + s.Dir * along;
        list.AddLine(centre, dot, ImGui.ColorConvertFloat4ToU32(colours[(int)ImGuizmoColor.ScaleLine]), 3f);
        list.AddCircleFilled(dot, DotRadius, ImGui.ColorConvertFloat4ToU32(colours[(int)ImGuizmoColor.Selection]));
        DrawLabel($"Scale {scale:0.00}");
    }

    /// <summary>The ring about <paramref name="axis"/> as window points, as ImGuizmo draws it (closed: last = first).</summary>
    private static Vector2[] RingPoints(Screen screen, Vector3 origin, Vector3 axis, float radius)
    {
        var u = Vector3.Normalize(Vector3.Cross(axis, MathF.Abs(axis.Y) > 0.9f ? Vector3.UnitX : Vector3.UnitY));
        var w = Vector3.Cross(axis, u);
        var points = new Vector2[65];
        for (int k = 0; k <= 64; k++)
        {
            float a = k / 64f * MathF.Tau;
            points[k] = screen.Point(origin + (u * MathF.Cos(a) + w * MathF.Sin(a)) * radius);
        }
        return points;
    }

    /// <summary>The world axis of the ring under the cursor (within a few pixels of where ImGuizmo draws it), or null.</summary>
    private static Vector3? RingUnderCursor(Screen screen, Vector3 origin, float radius)
    {
        var mouse = ImGui.GetIO().MousePos;
        Vector3? best = null;
        float bestD = 8f;   // pixels
        foreach (var axis in new[] { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ })
        {
            var points = RingPoints(screen, origin, axis, radius);
            for (int k = 1; k < points.Length; k++)
            {
                float dist = DistanceToSegment(mouse, points[k - 1], points[k]);
                if (dist < bestD) (best, bestD) = (axis, dist);
            }
        }
        return best;
    }

    /// <summary>A ring in ImGuizmo's highlight colour (hovered or being dragged).</summary>
    private static unsafe void DrawRing(Screen screen, Vector3 origin, Vector3 axis, float radius)
    {
        var points = RingPoints(screen, origin, axis, radius);
        var colour = ImGui.ColorConvertFloat4ToU32(ImGuizmo.GetStyle().Colors[(int)ImGuizmoColor.Selection]);
        var list = ImGui.GetBackgroundDrawList();
        for (int k = 1; k < points.Length; k++) list.AddLine(points[k - 1], points[k], colour, 3f);
    }

    private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        var ab = b - a;
        float t = Math.Clamp(Vector2.Dot(p - a, ab) / MathF.Max(ab.LengthSquared(), 1e-6f), 0f, 1f);
        return Vector2.Distance(p, a + ab * t);
    }

    /// <summary>Where the cursor's ray meets the plane through <paramref name="origin"/> square to the axis, or null
    /// when the plane is edge-on.</summary>
    private static Vector3? OnRingPlane(Vector3 origin, Vector3 axis, Matrix4x4 viewProjection, Vector2 viewport)
    {
        var ray = CameraMath.ScreenRay(viewProjection, ImGui.GetIO().MousePos, viewport);
        float along = Vector3.Dot(ray.Direction, axis);
        if (MathF.Abs(along) < 1e-4f) return null;
        return ray.Origin + ray.Direction * (Vector3.Dot(origin - ray.Origin, axis) / along);
    }

    /// <summary>Turns the prop about the grabbed ring's axis by the angle the cursor has swept round the centre
    /// (Shift: 15° steps), and reads its Euler angles back.</summary>
    private void DragRing(ToolContext c, Decoration d, (Vector3 Axis, Matrix4x4 From, Vector3 Start) t, Vector3 origin, Matrix4x4 viewProjection, Vector2 viewport)
    {
        HasMouse = true;
        if (!ImGui.IsMouseDown(ImGuiMouseButton.Left))
        {
            _turning = null;
            _start = null;
            return;
        }
        if (OnRingPlane(origin, t.Axis, viewProjection, viewport) is not { } hit) return;
        var now = hit - origin;
        if (now.LengthSquared() < 1e-6f || t.Start.LengthSquared() < 1e-6f) return;
        float angle = MathF.Atan2(Vector3.Dot(Vector3.Cross(t.Start, now), t.Axis), Vector3.Dot(t.Start, now));
        if (ImGui.GetIO().KeyShift) angle = SnapAngle(angle);
        var (x, turn, z) = Decoration.FromOrientation(t.From * Matrix4x4.CreateFromAxisAngle(t.Axis, angle));
        var turned = d with { RotationX = x, Rotation = Wrap(turn), RotationZ = z };
        if (turned != d) c.Selection.UpdateProp(c.Nb, turned);
        DrawLabel($"Rotation {Degrees(turned.RotationX):0}° {Degrees(turned.Rotation):0}° {Degrees(turned.RotationZ):0}°");
    }

    /// <summary>Makes the window under the cursor (if any) ImGuizmo's alternative window.</summary>
    private static unsafe void UseHoveredWindow()
    {
        var hovered = ImGui.GetCurrentContext().HoveredWindow;
        if (hovered.Handle != null) ImGuizmo.SetAlternativeWindow(hovered);
    }

    /// <summary>The label for an ImGuizmo drag (what it changed, as now applied), or null while moving across.</summary>
    private static string? Label(Neighbourhood nb, Decoration start, Decoration raw, Decoration now)
    {
        if (Moved(raw.RotationX, start.RotationX) || Moved(raw.Rotation, start.Rotation) || Moved(raw.RotationZ, start.RotationZ))
            return $"Rotation {Degrees(now.RotationX):0}° {Degrees(now.Rotation):0}° {Degrees(now.RotationZ):0}°";
        if (Moved(raw.X, start.X) || Moved(raw.Z, start.Z)) return null;
        return Moved(MapPropPlacer.BaseHeight(nb, raw), MapPropPlacer.BaseHeight(nb, start)) ? $"Height {now.Lift:0.0#}" : null;
    }

    /// <summary>A small label by the cursor, over everything.</summary>
    private static void DrawLabel(string text)
    {
        var list = ImGui.GetForegroundDrawList();
        var at = ImGui.GetIO().MousePos + new Vector2(18f, 14f);
        list.AddText(at + Vector2.One, ImGui.ColorConvertFloat4ToU32(new Vector4(0f, 0f, 0f, 0.8f)), text);
        list.AddText(at, ImGui.ColorConvertFloat4ToU32(Vector4.One), text);
    }

    /// <summary>
    /// No dot at the centre (ImGuizmo draws one even when there is no centre handle) and no ImGuizmo text (this
    /// draws its own label).
    /// </summary>
    private void Style()
    {
        var style = ImGuizmo.GetStyle();
        style.CenterCircleSize = 0f;
        var colours = style.Colors;
        colours[(int)ImGuizmoColor.Text] = colours[(int)ImGuizmoColor.TextShadow] = Vector4.Zero;
        _styled = true;
    }

    /// <summary>Rounds what the drag changed since <paramref name="start"/>; untouched values keep their exact value.</summary>
    private static Decoration Snap(Decoration raw, Decoration start) => raw with
    {
        X = Moved(raw.X, start.X) ? MathF.Round(raw.X) : start.X,
        Z = Moved(raw.Z, start.Z) ? MathF.Round(raw.Z) : start.Z,
        Rotation = Moved(raw.Rotation, start.Rotation) ? Wrap(SnapAngle(raw.Rotation)) : start.Rotation,
        RotationX = Moved(raw.RotationX, start.RotationX) ? Signed(SnapAngle(raw.RotationX)) : start.RotationX,
        RotationZ = Moved(raw.RotationZ, start.RotationZ) ? Signed(SnapAngle(raw.RotationZ)) : start.RotationZ,
    };

    // Values rebuilt from the matrix drift by rounding errors even when their handle was not touched.
    private static bool Moved(float value, float start) => MathF.Abs(value - start) > 1e-3f;

    private static float SnapAngle(float a) => MathF.Round(a / AngleStep) * AngleStep;

    private static float Degrees(float a) => a * 180 / MathF.PI;

    /// <summary>An angle in [0, 2π) (the turn).</summary>
    private static float Wrap(float a) => (a % MathF.Tau + MathF.Tau) % MathF.Tau;

    /// <summary>An angle in [-π, π) (rotations X and Z).</summary>
    private static float Signed(float a) => a - MathF.Tau * MathF.Floor((a + MathF.PI) / MathF.Tau);

    /// <summary>World points to window points, the way ImGuizmo places its handles.</summary>
    private readonly record struct Screen(Matrix4x4 ViewProjection, Vector2 Size, Vector3 CameraRight)
    {
        public Vector2 Point(Vector3 p)
        {
            var ndc = Ndc(p);
            return new Vector2((ndc.X + 1) * 0.5f * Size.X, (1 - ndc.Y) * 0.5f * Size.Y);
        }

        /// <summary>ImGuizmo's arrow length in world units at <paramref name="p"/>: a fixed size in clip space, measured
        /// along the camera's right (corrected for the window's aspect ratio as ImGuizmo does).</summary>
        public float ArrowLength(Vector3 p)
        {
            var axis = Ndc(p + CameraRight) - Ndc(p);
            float ratio = Size.X / Size.Y;
            if (ratio < 1) axis.X *= ratio;
            else axis.Y /= ratio;
            return GizmoSize / MathF.Max(axis.Length(), 1e-6f);
        }

        private Vector2 Ndc(Vector3 p)
        {
            var v = Vector4.Transform(new Vector4(p, 1), ViewProjection);
            return new Vector2(v.X, v.Y) / v.W;
        }
    }
}
