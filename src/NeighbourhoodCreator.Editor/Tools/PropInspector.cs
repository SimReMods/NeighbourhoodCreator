using System.Numerics;
using Hexa.NET.ImGui;
using NeighbourhoodCreator.Editor.Rendering;
using NeighbourhoodCreator.Editor.UI.Theme;
using NeighbourhoodCreator.Core.Editing;
using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Editor.Tools;

/// <summary>
/// A selected map prop: its box outline on the map, deleting it, and its panel (rotation, scale, height,
/// delete); the Select tool turns it interactively with R. Used by the Select tool, which picks props as well as lots.
/// </summary>
public static class PropInspector
{

    /// <summary>The prop's box: its footprint (scaled and rotated) from its lowest to its highest point.</summary>
    public static void DrawBox(ToolContext c, Decoration d, Vector4 color)
    {
        if (!d.IsProp || c.Nb.PropType(d.Prop) is not { } type) return;
        var (bottom, top) = MapPropModels.Heights(type);
        var basePoint = new Vector3(d.X, MapPropPlacer.BaseHeight(c.Nb, d), d.Z);
        // Bottom at least at the ground: hulls and bridge piers reach below the water line.
        c.Scene.Overlay.Box(basePoint, type.FootprintX * d.Scale / 2, type.FootprintZ * d.Scale / 2,
            MathF.Max(bottom * d.Scale, -0.5f), top * d.Scale, d.Orientation, color);
    }

    public static void Delete(ToolContext c)
    {
        int i = c.Selection.PropIndex(c.Nb);
        if (i < 0) return;
        var target = c.Nb.Decorations.Items[i];
        c.Document.BeginEdit("Delete prop");
        bool removed = false;
        c.Nb.Decorations.RemoveWhere(d => !removed && d == target && (removed = true));
        c.Selection.ClearProp();
    }

    /// <summary>The panel columns for the selected prop.</summary>
    public static void Draw(ToolContext c, Decoration d)
    {
        var type = c.Nb.PropType(d.Prop);
        SimsWidgets.Header(type?.Name ?? d.Prop ?? "Prop");
        if (type is not null)
        {
            ImGui.TextUnformatted(type.Group);
            ImGui.TextDisabled($"{type.FootprintX * d.Scale:0.#} x {type.FootprintZ * d.Scale:0.#} tiles");
        }
        ImGui.TextDisabled("Map art only: never part of a lot.");
        int index = c.Selection.PropIndex(c.Nb);
        if (c.PropConflicts.Get(c.Nb).TryGetValue(index, out var conflicts))
        {
            ImGui.PushStyleColor(ImGuiCol.Text, SimsPalette.Bad);
            if (conflicts.FirstOrDefault(k => k.Hidden) is { } hidden)
                UI.UiText.Wrapped($"Hidden in the game: it stands on lot {hidden.Lot.HouseId}. The game draws the lot's picture " +
                                  "over the background and props are not part of the lot, so it will not be seen. Move it off the lot.");
            else
                UI.UiText.Wrapped($"Too tall here: it reaches into lot {string.Join(", ", conflicts.Select(k => k.Lot.HouseId))} on the map. " +
                                  "The game draws the lot's picture over the background, so this part will be cut off. Move it away or make it smaller.");
            ImGui.PopStyleColor();
        }

        SimsWidgets.NextColumn();
        SimsWidgets.Header("Placement");
        const float toDeg = 180 / MathF.PI;
        var euler = new Vector3(d.RotationX * toDeg, d.Rotation * toDeg, d.RotationZ * toDeg);
        if (ImGui.DragFloat3("Rotation", ref euler, 0.5f, -360f, 360f, "%.0f°"))
            Change(c, "Rotate prop", d with { RotationX = euler.X / toDeg, Rotation = Wrap(euler.Y / toDeg), RotationZ = euler.Z / toDeg });
        if (ImGui.IsItemHovered()) SimsWidgets.Tooltip("Euler angles X, Y (the turn), Z, applied about the map's axes in the order Z, X, Y. The gizmo's rings do the same.");
        float scale = d.Scale;
        if (ImGui.SliderFloat("Scale", ref scale, 0.3f, 3f, "%.2f"))
            Change(c, "Scale prop", d with { Scale = scale });
        float lift = d.Lift;
        if (ImGui.DragFloat("Height", ref lift, 0.05f, -20f, 40f, "%.2f tiles"))
            Change(c, "Raise prop", d with { Lift = lift });
        if (ImGui.IsItemHovered()) SimsWidgets.Tooltip("Above (or below) the ground it stands on. The gizmo's up arrow does the same.");
        if (ImGui.Button("Delete prop")) Delete(c);
    }

    // Sliders send a value every frame while dragged: one undo step per drag, opened when it starts.
    private static void Change(ToolContext c, string label, Decoration changed)
    {
        if (ImGui.IsItemActivated() || !ImGui.IsItemActive()) c.Document.BeginEdit(label);
        c.Selection.UpdateProp(c.Nb, changed);
    }

    private static float Wrap(float a) => (a % MathF.Tau + MathF.Tau) % MathF.Tau;
}
