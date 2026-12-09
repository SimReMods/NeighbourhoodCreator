using System.Numerics;
using Hexa.NET.ImGui;
using NeighbourhoodCreator.Editor.UI.Theme;
using NeighbourhoodCreator.Core.Editing;

namespace NeighbourhoodCreator.Editor.Tools;

/// <summary>Drag a path to carve a river channel below the water level.</summary>
public sealed class RiverTool : ITool
{
    private float _width = 20, _depth = 3.5f, _bank = 5, _hardness = 0.4f;
    private bool _sandy = true;
    private Vector2? _last;

    public string Name => "River";
    public Icon Icon => Icon.River;
    public string Hint => "Drag along the river's course.";

    public void Update(ToolContext c)
    {
        BrushKeys.Size(ref _width, 4, 60);
        BrushKeys.Hardness(ref _hardness, 0.95f);
        c.Scene.TerrainOverlay.Brush = c.Hit is { } h ? new Vector4(h.X, h.Z, _width / 2, 1) : Vector4.Zero;
        c.Scene.TerrainOverlay.BrushColor = new Vector4(0.3f, 0.5f, 1f, 0.9f);
    }

    public void OnPress(ToolContext c)
    {
        if (c.Ground is not { } g) return;
        c.Document.BeginEdit("Carve river");
        _last = g;
        RiverCarver.CarveSegment(c.Nb, g.X, g.Y, g.X, g.Y, Profile);
    }

    public void OnDrag(ToolContext c)
    {
        if (_last is not { } last || c.Ground is not { } g) return;
        if (Vector2.Distance(last, g) < 3) return;
        RiverCarver.CarveSegment(c.Nb, last.X, last.Y, g.X, g.Y, Profile);
        _last = g;
    }

    public void OnRelease(ToolContext c) => _last = null;

    private RiverCarver.RiverProfile Profile => new(_width, _depth, _bank, _sandy, _hardness);

    public void DrawSettings(ToolContext c)
    {
        if (!SimsWidgets.BeginColumns("river", 2)) return;
        SimsWidgets.NextColumn();
        SimsWidgets.Header("Channel");
        ImGui.SliderFloat("Width", ref _width, 4, 60, "%.0f tiles");
        ImGui.SliderFloat("Depth", ref _depth, 0.5f, 8);
        ImGui.SliderFloat("Hardness", ref _hardness, 0, 0.95f);
        if (ImGui.IsItemHovered()) SimsWidgets.Tooltip("Low: a bowl with wide, gentle banks. High: a flat bed with steep walls. Shift+[ / ]");
        ImGui.SliderFloat("Bank width", ref _bank, 1, 20);
        if (ImGui.IsItemHovered()) SimsWidgets.Tooltip("How far the land eases down to the water outside the channel.");
        SimsWidgets.NextColumn();
        SimsWidgets.Header("Water");
        ImGui.Checkbox("Sandy banks", ref _sandy);
        float wl = c.Nb.Settings.WaterLevel;
        if (ImGui.DragFloat("Water level", ref wl, 0.05f)) c.Nb.Settings.WaterLevel = wl;
        SimsWidgets.EndColumns();
    }

    public void Deactivate(ToolContext c) => c.Scene.TerrainOverlay.Brush = Vector4.Zero;
}
