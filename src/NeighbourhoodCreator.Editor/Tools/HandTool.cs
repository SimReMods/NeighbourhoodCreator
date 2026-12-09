using System.Numerics;
using Hexa.NET.ImGui;
using NeighbourhoodCreator.Editor.UI.Theme;
using NeighbourhoodCreator.Core.Editing;
using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Editor.Tools;

/// <summary>
/// The game's hand: click a lot to select it, drag it to move it along the roads; click a map prop to select it
/// (shown in a box), drag it to move it, R to turn it with the mouse. The selection's properties are edited in the control panel.
/// Props win over lots under the cursor: they stand on top of the map and are smaller targets.
/// </summary>
public sealed class HandTool : ITool
{
    private LotPlacement? _preview;
    private Guid? _hover;
    private bool _moving;
    private Vector2 _pressGround;
    private bool _movingProp, _propEdited;
    private Vector2 _propStart;
    // R: interactive rotation of the selected prop (turns with the cursor around its centre until a click).
    private bool _rotating;
    private float _rotStart, _angleStart;
    // G: grab the selected prop (it follows the cursor until a click). X / Y / Z lock it to that axis, Shift+X / Y /
    // Z to the plane without it, as in Blender (Y is up; the same key again unlocks).
    private enum GrabLock { None, X, Y, Z, NotX, NotY, NotZ }
    private bool _grabbing;
    private Vector2 _grabStart, _grabOffset;
    private float _grabStartLift;      // the lift the free grab keeps (0 after G again: on the ground)
    private float _grabOriginalLift;   // the lift before the grab (Esc puts it back)
    private Vector3 _grabPoint;                 // the prop's base in the world when the grab began
    private NeighbourhoodCreator.Core.Geometry.Ray? _grabRay;   // the cursor ray when the grab began
    private GrabLock _lock;

    /// <summary>A prop is being turned (R) or grabbed (G): the editor leaves its own keys (G = grid) alone.</summary>
    public bool Transforming => _rotating || _grabbing;
    private const float SnapStep = MathF.PI / 12;

    public string Name => "Select";
    public Icon Icon => Icon.Hand;
    public string Hint => "Click to select, drag to move. G: grab (then X/Y/Z to lock, G to drop to the ground), R: rotate, Delete: remove.";

    /// <summary>The lot under a ground point (its buildable part wins over a road strip shared with a neighbour).</summary>
    public static Lot? LotAt(Neighbourhood nb, Vector2 g) =>
        nb.Lots.FirstOrDefault(l => l.Buildable.Contains(g.X, g.Y))
        ?? nb.Lots.FirstOrDefault(l => l.Footprint.Contains(g.X, g.Y));

    public void Update(ToolContext c)
    {
        _preview = null;
        int selProp = c.Selection.PropIndex(c.Nb);
        c.PropConflicts.DrawAll(c, selProp);
        if (selProp >= 0)
        {
            if (!_grabbing) RotateProp(c, selProp);
            if (!_rotating) GrabProp(c, c.Selection.PropIndex(c.Nb));
            selProp = c.Selection.PropIndex(c.Nb);
            // A selected prop with a problem keeps the warning colour (the panel says why).
            if (selProp >= 0)
                PropInspector.DrawBox(c, c.Nb.Decorations.Items[selProp],
                    c.PropConflicts.Get(c.Nb).ContainsKey(selProp) ? SimsPalette.Bad : SimsPalette.Cyan);
        }
        int hoverProp = c.Hit is null ? -1 : PropPicker.IndexAt(c);
        if (hoverProp >= 0 && hoverProp != selProp && !_moving && !_movingProp)
            PropInspector.DrawBox(c, c.Nb.Decorations.Items[hoverProp], SimsPalette.Highlight with { W = 0.75f });
        if (_movingProp)
        {
            DragProp(c);
            return;
        }
        _hover = hoverProp < 0 && c.Ground is { } g ? LotAt(c.Nb, g)?.Id : null;
        if (_hover is { } hid && hid != c.Selection.LotId && c.Nb.Lots.FirstOrDefault(l => l.Id == hid) is { } hovered)
            c.Scene.Overlay.OutlineRect(c.Nb, hovered.Footprint, SimsPalette.Cyan with { W = 0.9f });

        if (!_moving || c.Ground is not { } ground || c.Selection.Lot(c.Nb) is not { } sel) return;
        // Small jitters while clicking should not count as a move.
        if (Vector2.Distance(ground, _pressGround) < 3) return;
        // Snap evaluates against the template, a clone with the moved lot's id, so the lot itself is ignored.
        // The result is reused while the cursor stays on the same tile and nothing it depends on changed.
        var nb = c.Nb;
        var key = ((int)ground.X, (int)ground.Y, c.Ctrl, sel.Id, sel.Size, nb, nb.Roads.Version, nb.LotsVersion, nb.Terrain.Version);
        if (_snapKey != key)
        {
            _snapKey = key;
            _snapResult = c.LotPlacer.Snap(nb, ground, sel.Clone(), preferCorners: !c.Ctrl);
        }
        _preview = _snapResult;
        if (_preview is not null) LotVisuals.DrawPlacement(c, _preview);
    }

    private (int X, int Z, bool Ctrl, Guid Lot, int Size, Neighbourhood Nb, int Roads, int Lots, int Terrain)? _snapKey;
    private LotPlacement? _snapResult;

    public void OnPress(ToolContext c)
    {
        if (_rotating || _grabbing)
        {
            _rotating = _grabbing = false;   // the click keeps the new angle / place
            return;
        }
        _pressGround = c.Ground ?? default;
        int prop = c.Hit is null ? -1 : PropPicker.IndexAt(c);
        if (prop >= 0)
        {
            c.Selection.SelectProp(c.Nb, prop);
            var d = c.Nb.Decorations.Items[prop];
            _propStart = new Vector2(d.X, d.Z);
            _movingProp = true;
            _propEdited = false;
            return;
        }
        c.Selection.ClearProp();
        var hit = c.Ground is { } g ? LotAt(c.Nb, g) : null;
        c.Selection.LotId = hit?.Id;
        _moving = hit is not null;
        _pressGround = c.Ground ?? default;
    }

    /// <summary>
    /// R starts turning the selected prop: it follows the cursor's angle around the prop's centre (Shift snaps to
    /// 15°) until a click keeps it; Esc or a right click puts it back. One undo step.
    /// </summary>
    private void RotateProp(ToolContext c, int index)
    {
        var d = c.Nb.Decorations.Items[index];
        var io = ImGui.GetIO();
        if (!_rotating)
        {
            if (io.WantTextInput || !ImGui.IsKeyPressed(ImGuiKey.R, false) || c.Ground is not { } g0) return;
            _rotStart = d.Rotation;
            _angleStart = MathF.Atan2(g0.Y - d.Z, g0.X - d.X);
            c.Document.BeginEdit("Turn prop");
            _rotating = true;
            return;
        }
        if (ImGui.IsKeyPressed(ImGuiKey.Escape, false) || ImGui.IsMouseClicked(ImGuiMouseButton.Right))
        {
            c.Selection.UpdateProp(c.Nb, d with { Rotation = _rotStart });
            _rotating = false;
            return;
        }
        if (c.Ground is not { } g) return;
        var centre = new Vector2(d.X, d.Z);
        if (Vector2.Distance(g, centre) < 0.5f) return;   // too close to the centre for a stable angle
        float r = _rotStart + MathF.Atan2(g.Y - d.Z, g.X - d.X) - _angleStart;
        if (io.KeyShift) r = MathF.Round(r / SnapStep) * SnapStep;
        r = (r % MathF.Tau + MathF.Tau) % MathF.Tau;
        if (r != d.Rotation) c.Selection.UpdateProp(c.Nb, d with { Rotation = r });
        c.Scene.Overlay.Polyline(c.Nb, [centre, g], SimsPalette.Cyan);
    }

    /// <summary>G grabs the selected prop: it follows the cursor until a click drops it; Esc or a right click puts it back.</summary>
    /// <summary>
    /// Starts grabbing the selected prop, as G does (a pasted copy starts grabbed). <paramref name="newEdit"/>: open
    /// an undo step for the move (a paste already opened one, so the paste and its move undo together).
    /// </summary>
    public void StartGrab(ToolContext c, Decoration d, bool newEdit)
    {
        if (c.Ground is not { } g0) return;
        _grabStart = new Vector2(d.X, d.Z);
        _grabStartLift = _grabOriginalLift = d.Lift;
        _grabOffset = _grabStart - g0;
        _grabPoint = new Vector3(d.X, MapPropPlacer.BaseHeight(c.Nb, d), d.Z);
        _grabRay = c.CursorRay;
        _lock = GrabLock.None;
        if (newEdit) c.Document.BeginEdit("Move prop");
        _grabbing = true;
        _rotating = false;
    }

    private void GrabProp(ToolContext c, int index)
    {
        if (index < 0) return;
        var d = c.Nb.Decorations.Items[index];
        if (!_grabbing)
        {
            if (ImGui.GetIO().WantTextInput || !ImGui.IsKeyPressed(ImGuiKey.G, false)) return;
            StartGrab(c, d, newEdit: true);
            return;
        }
        if (ImGui.IsKeyPressed(ImGuiKey.Escape, false) || ImGui.IsMouseClicked(ImGuiMouseButton.Right))
        {
            c.Selection.UpdateProp(c.Nb, d with { X = _grabStart.X, Z = _grabStart.Y, Lift = _grabOriginalLift });
            _grabbing = false;
            return;
        }
        UpdateLock();
        // G again: down onto the ground (no lift), following the ground under the cursor.
        if (!ImGui.GetIO().WantTextInput && ImGui.IsKeyPressed(ImGuiKey.G, false))
        {
            _lock = GrabLock.None;
            _grabStartLift = 0;
        }
        float max = c.Nb.WorldSize - 0.01f;
        Decoration moved;
        if (_lock == GrabLock.None)
        {
            // Free: the prop follows the ground under the cursor, keeping its lift.
            if (c.Ground is not { } g) return;
            var target = g + _grabOffset;
            moved = d with { X = Math.Clamp(target.X, 0, max), Z = Math.Clamp(target.Y, 0, max), Lift = _grabStartLift };
        }
        else
        {
            // Locked: straight along the axis or across the plane from where the grab began, by how far the cursor
            // moved; the prop keeps its height in the world unless the lock includes Y.
            DrawLock(c);
            if (_grabRay is not { } r0 || c.CursorRay is not { } r1 || Project(r0) is not { } a || Project(r1) is not { } b) return;
            var p = _grabPoint + (b - a);
            float x = Math.Clamp(p.X, 0, max), z = Math.Clamp(p.Z, 0, max);
            moved = d with { X = x, Z = z, Lift = p.Y - MapPropPlacer.BaseHeight(c.Nb, x, z) };
        }
        if (moved != d) c.Selection.UpdateProp(c.Nb, moved);
    }

    /// <summary>X / Y / Z (Shift: the plane without that axis) choose the lock; the same choice again clears it.</summary>
    private void UpdateLock()
    {
        bool shift = ImGui.GetIO().KeyShift;
        foreach (var (key, axis, plane) in new[] { (ImGuiKey.X, GrabLock.X, GrabLock.NotX), (ImGuiKey.Y, GrabLock.Y, GrabLock.NotY), (ImGuiKey.Z, GrabLock.Z, GrabLock.NotZ) })
        {
            if (!ImGui.IsKeyPressed(key, false)) continue;
            var wanted = shift ? plane : axis;
            _lock = _lock == wanted ? GrabLock.None : wanted;
        }
    }

    private static Vector3 AxisOf(GrabLock l) => l switch
    {
        GrabLock.X or GrabLock.NotX => Vector3.UnitX,
        GrabLock.Y or GrabLock.NotY => Vector3.UnitY,
        _ => Vector3.UnitZ,
    };

    /// <summary>Where the cursor ray meets the lock: the closest point on the axis line, or the hit on the plane
    /// (both through the grab's start point). Null when the ray runs along the axis or the plane.</summary>
    private Vector3? Project(NeighbourhoodCreator.Core.Geometry.Ray ray)
    {
        var a = AxisOf(_lock);
        var dir = Vector3.Normalize(ray.Direction);
        var w = _grabPoint - ray.Origin;
        if (_lock is GrabLock.X or GrabLock.Y or GrabLock.Z)
        {
            float b = Vector3.Dot(a, dir), denom = 1 - b * b;
            if (denom < 1e-4f) return null;
            float t = (b * Vector3.Dot(dir, w) - Vector3.Dot(a, w)) / denom;
            return _grabPoint + a * t;
        }
        float dn = Vector3.Dot(dir, a);
        if (MathF.Abs(dn) < 1e-4f) return null;
        return ray.Origin + dir * (Vector3.Dot(w, a) / dn);
    }

    /// <summary>The lock's axis (or the plane's two axes) through the grab's start point, in the gizmo's colours.</summary>
    private void DrawLock(ToolContext c)
    {
        const float reach = 400;
        var colours = new Dictionary<Vector3, Vector4>
        {
            [Vector3.UnitX] = new(0.95f, 0.25f, 0.25f, 0.9f),
            [Vector3.UnitY] = new(0.3f, 0.9f, 0.3f, 0.9f),
            [Vector3.UnitZ] = new(0.3f, 0.45f, 1f, 0.9f),
        };
        var axis = AxisOf(_lock);
        var shown = _lock is GrabLock.X or GrabLock.Y or GrabLock.Z ? [axis] : colours.Keys.Where(k => k != axis).ToArray();
        foreach (var a in shown) c.Scene.Overlay.Line(_grabPoint - a * reach, _grabPoint + a * reach, colours[a]);
    }

    /// <summary>Moves the selected prop with the cursor (one undo step per drag).</summary>
    private void DragProp(ToolContext c)
    {
        if (c.Ground is not { } ground) return;
        int i = c.Selection.PropIndex(c.Nb);
        if (i < 0) return;
        var offset = ground - _pressGround;
        // Small jitters while clicking should not count as a move.
        if (!_propEdited && offset.Length() < 1.5f) return;
        if (!_propEdited)
        {
            c.Document.BeginEdit("Move prop");
            _propEdited = true;
        }
        var target = _propStart + offset;
        float max = c.Nb.WorldSize - 0.01f;
        var d = c.Nb.Decorations.Items[i];
        c.Selection.UpdateProp(c.Nb, d with { X = Math.Clamp(target.X, 0, max), Z = Math.Clamp(target.Y, 0, max) });
    }

    public void OnRelease(ToolContext c)
    {
        if (_movingProp)
        {
            _movingProp = false;
            return;
        }
        if (_moving && _preview is { IsValid: true } p && c.Selection.Lot(c.Nb) is { } sel &&
            (p.Candidate.TileX != sel.TileX || p.Candidate.TileY != sel.TileY || p.Candidate.RoadEdge != sel.RoadEdge ||
             !p.Candidate.ExtraRoadEdges.SequenceEqual(sel.ExtraRoadEdges)))
        {
            c.Document.BeginEdit("Move lot");
            LotPlacer.Commit(c.Nb, p, sel);
        }
        _moving = false;
        _preview = null;
    }

    public void DrawSettings(ToolContext c)
    {
        int prop = c.Selection.PropIndex(c.Nb);
        if (prop >= 0)
        {
            if (!SimsWidgets.BeginColumns("hand-prop", 4)) return;
            SimsWidgets.NextColumn();
            LotInspector.DrawList(c);
            SimsWidgets.NextColumn();
            PropInspector.Draw(c, c.Nb.Decorations.Items[prop]);
            SimsWidgets.EndColumns();
            return;
        }
        var sel = c.Selection.Lot(c.Nb);
        if (!SimsWidgets.BeginColumns(sel is null ? "hand" : "hand-lot", sel is null ? [1f, 1f, 1f, 1f] : [1.1f, 1.2f, 1.1f, 1f, 1.1f])) return;
        SimsWidgets.NextColumn();
        LotInspector.DrawList(c);
        if (sel is null)
        {
            SimsWidgets.NextColumn();
            SimsWidgets.Header("No lot selected");
            UI.UiText.Wrapped("Click a lot on the map (or in the list) to select it. Drag a selected lot to slide it along its road or onto another road. Click a prop to select, move, turn or scale it.");
        }
        else
        {
            SimsWidgets.NextColumn();
            LotInspector.DrawIdentity(c, sel);
            SimsWidgets.NextColumn();
            LotInspector.DrawShape(c, sel);
            SimsWidgets.NextColumn();
            LotInspector.DrawMargins(c, sel);
            SimsWidgets.NextColumn();
            LotInspector.DrawStatus(c, sel);
        }
        SimsWidgets.EndColumns();
    }

    public void Deactivate(ToolContext c)
    {
        _preview = null;
        _moving = false;
        _movingProp = false;
        _rotating = false;
        _grabbing = false;
        _hover = null;
    }
}
