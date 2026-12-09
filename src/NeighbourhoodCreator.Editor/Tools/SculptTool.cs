using Hexa.NET.ImGui;
using NeighbourhoodCreator.Editor.UI.Theme;
using NeighbourhoodCreator.Core.Editing;

namespace NeighbourhoodCreator.Editor.Tools;

public sealed class SculptTool : BrushTool
{
    private SculptMode _mode = SculptMode.Raise;
    private float _flattenTarget;
    private bool _pickTargetOnPress = true;

    public override string Name => "Sculpt";
    public override Icon Icon => Icon.Sculpt;
    public override string Hint => "Drag to sculpt. Shift: invert.";
    protected override string UndoLabel => $"Sculpt ({_mode})";

    protected override void BeginStroke(ToolContext c)
    {
        if (_mode == SculptMode.Flatten && _pickTargetOnPress && c.Hit is { } h) _flattenTarget = h.Y;
    }

    protected override void Apply(ToolContext c)
    {
        var g = c.Ground!.Value;
        var mode = _mode;
        if (c.Shift && mode == SculptMode.Raise) mode = SculptMode.Lower;
        else if (c.Shift && mode == SculptMode.Lower) mode = SculptMode.Raise;
        TerrainSculpt.Apply(c.Nb.Terrain, mode, Brush, g.X, g.Y, c.DeltaTime, _flattenTarget);
    }

    protected override void DrawOptions(ToolContext c)
    {
        SimsWidgets.Header("Mode");
        int i = 0;
        foreach (var m in Enum.GetValues<SculptMode>())
        {
            if (SimsWidgets.Toggle(m.ToString(), _mode == m, new System.Numerics.Vector2(76, 0))) _mode = m;
            if (++i % 3 != 0) ImGui.SameLine();
        }
        if (i % 3 != 0) ImGui.NewLine();
        if (_mode == SculptMode.Flatten)
        {
            ImGui.Checkbox("Pick height on click", ref _pickTargetOnPress);
            ImGui.DragFloat("Target height", ref _flattenTarget, 0.1f);
        }
    }
}
