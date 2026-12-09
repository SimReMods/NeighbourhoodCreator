using NeighbourhoodCreator.Editor.UI;
using System.Numerics;
using Hexa.NET.ImGui;
using NeighbourhoodCreator.Editor.UI.Theme;
using NeighbourhoodCreator.Core.Editing;
using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Editor.Tools;

/// <summary>Drag to lay roads on the road grid (straight or L-shaped). Shift-drag removes roads.</summary>
public sealed class RoadTool : ITool
{
    private (int, int)? _start;
    private (int Cx, int Cy)? _hover;
    private bool _erase;

    public string Name => "Roads";
    public Icon Icon => Icon.Road;
    public string Hint => "Shift erases.";

    public void Update(ToolContext c)
    {
        c.Scene.TerrainOverlay.ShowGrid = true;
        _hover = c.Ground is { } g ? c.Nb.Roads.CellAt(g.X, g.Y) : null;
        if (_hover is not { } h) return;
        var cells = _start is { } s ? RoadEditor.LineCells(s, h) : [h];
        bool erase = _start is not null ? _erase : c.Shift;
        var color = erase ? new Vector4(1, 0.25f, 0.2f, 0.45f) : new Vector4(1, 1, 1, 0.35f);
        foreach (var (cx, cy) in cells)
            if (c.Nb.Roads.InBounds(cx, cy)) c.Scene.Overlay.FillRect(c.Nb, c.Nb.Roads.CellRect(cx, cy), color, 11);
    }

    public void OnPress(ToolContext c)
    {
        _start = _hover;
        _erase = c.Shift;
    }

    public void OnRelease(ToolContext c)
    {
        if (_start is not { } s || _hover is not { } h) { _start = null; return; }
        c.Document.BeginEdit(_erase ? "Erase road" : "Build road");
        RoadEditor.Apply(c.Nb, RoadEditor.LineCells(s, h), add: !_erase);
        _start = null;
    }

    public void DrawSettings(ToolContext c)
    {
        if (!SimsWidgets.BeginColumns("roads", 2)) return;
        SimsWidgets.NextColumn();
        SimsWidgets.Header("Road grid");
        if (ImGui.Button("Level terrain under all roads"))
        {
            c.Document.BeginEdit("Level roads");
            RoadEditor.LevelUnderRoads(c.Nb, c.Nb.Roads.Cells().ToList());
        }
        SimsWidgets.NextColumn();
        SimsWidgets.Header("Look");
        var s = c.Nb.Settings;
        string[] names = ["Full strip", "Asphalt only", "Classic (home map)", "Downtown", "Vacation Island", "Studio Town", "Magic Town dirt"];
        int style = (int)s.RoadStyle;
        if (ImGui.Combo("Look", ref style, names, names.Length)) s.RoadStyle = (RoadStyle)style;
        SimsWidgets.EndColumns();
    }

    public void Deactivate(ToolContext c)
    {
        c.Scene.TerrainOverlay.ShowGrid = false;
        _start = null;
    }
}
