using NeighbourhoodCreator.Editor.UI;
using System.Numerics;
using Hexa.NET.ImGui;
using NeighbourhoodCreator.Editor.UI.Theme;
using NeighbourhoodCreator.Core.Editing;
using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Editor.Tools;

/// <summary>
/// Paints the ground textures. Lot ground comes in the game's swatch pairs (<see cref="GroundSwatches"/>): each row
/// shows a swatch's two textures, full grass and bare; they blend freely, and a lot shows the swatch painted most on
/// it. The grass brush turns bare into grass within each swatch (Shift: grass into bare, for worn paths).
/// Map-only materials (rock, mud, concrete…) are for the background art; under a lot the game shows its swatch.
/// </summary>
public sealed class PaintTool : BrushTool
{
    private enum Mode { Swatch, Grass, MapOnly }

    private Mode _mode = Mode.Swatch;
    private int _swatch = GroundSwatches.Sand;
    private bool _grassEnd;
    private TerrainMaterial _material = TerrainMaterial.Rock;
    private float _snowLine = 20;
    private bool _snow;
    private bool _slopesOnly;
    private float _slopeDegrees = 40;

    private static IReadOnlyList<TerrainMaterial> MapOnly => TerrainMaterials.MapOnly;

    /// <summary>Chip colours of the map-only materials.</summary>
    public static readonly Dictionary<TerrainMaterial, Vector4> Swatches = new()
    {
        [TerrainMaterial.Rock] = new(0.63f, 0.57f, 0.48f, 1),
        [TerrainMaterial.Mud] = new(0.32f, 0.27f, 0.19f, 1),
        [TerrainMaterial.Concrete] = new(0.59f, 0.59f, 0.55f, 1),
        [TerrainMaterial.Brick] = new(0.77f, 0.49f, 0.52f, 1),
        [TerrainMaterial.Clay] = new(0.67f, 0.46f, 0.18f, 1),
    };

    public override string Name => "Paint";
    public override Icon Icon => Icon.Paint;
    protected override int OptionColumns => 3;
    protected override float[] OptionWeights => [2.2f, 1f, 1f];

    public override string Hint => _mode switch
    {
        Mode.Grass => "Drag to grow grass. Shift: wear bare.",
        _ => "Drag to paint.",
    };

    protected override string UndoLabel => _mode switch
    {
        Mode.Swatch => $"Paint {GroundSwatches.Get(_swatch).Name}",
        Mode.Grass => "Paint grass",
        _ => $"Paint {_material}",
    };

    protected override Vector4 RingColor => _mode switch
    {
        Mode.Swatch => Chip(GroundSwatches.Get(_swatch), _grassEnd),
        Mode.Grass => new(0.4f, 0.85f, 0.35f, 0.95f),
        _ => Swatches[_material] with { W = 0.95f },
    };

    private static Vector4 Chip(GroundSwatch s, bool grassEnd)
    {
        var (r, g, b) = s.Flat(grassEnd ? 1 : 0);
        return new Vector4(r / 255f, g / 255f, b / 255f, 1);
    }

    protected override void Apply(ToolContext c)
    {
        var g = c.Ground!.Value;
        var mask = _slopesOnly ? MaterialPainter.SlopeMask(c.Nb, _slopeDegrees) : null;
        switch (_mode)
        {
            case Mode.Swatch:
                MaterialPainter.Paint(c.Nb.Materials, TerrainMaterials.For(_swatch, _grassEnd), Brush, g.X, g.Y, c.DeltaTime, mask);
                break;
            case Mode.Grass:
                MaterialPainter.PaintGrass(c.Nb.Materials, !c.Shift, Brush, g.X, g.Y, c.DeltaTime);
                break;
            default:
                MaterialPainter.Paint(c.Nb.Materials, _material, Brush, g.X, g.Y, c.DeltaTime, mask);
                break;
        }
    }

    protected override void DrawOptions(ToolContext c)
    {
        // Lot ground: the swatch pairs in a grid (grass chip | bare chip); the chosen one is named in the header.
        var chosen = GroundSwatches.Get(_swatch);
        SimsWidgets.Header(_mode == Mode.Swatch
            ? $"Lot ground: {chosen.Name}, {(_grassEnd ? "grass" : "bare")}"
            : "Lot ground (grass | bare)");
        const int perRow = 5;
        int n = 0;
        foreach (var s in GroundSwatches.All)
        {
            if (n++ % perRow != 0) ImGui.SameLine(0, 10);
            ImGui.BeginGroup();
            foreach (bool grassEnd in new[] { true, false })
            {
                if (!grassEnd) ImGui.SameLine(0, 2);
                bool sel = _mode == Mode.Swatch && _swatch == s.Id && _grassEnd == grassEnd;
                if (ChipButton($"##{s.Id}{grassEnd}", Chip(s, grassEnd), sel))
                    (_mode, _swatch, _grassEnd) = (Mode.Swatch, s.Id, grassEnd);
                if (ImGui.IsItemHovered())
                    SimsWidgets.Tooltip($"{s.Name}, {(grassEnd ? "full grass" : "bare")} (global 52 = {s.Id})");
            }
            ImGui.EndGroup();
        }

        SimsWidgets.NextColumn();
        SimsWidgets.Header("Map only");
        int i = 0;
        foreach (var m in MapOnly)
        {
            if (i++ % 3 != 0) ImGui.SameLine();
            if (ChipButton(m.ToString(), Swatches[m], _mode == Mode.MapOnly && m == _material))
                (_mode, _material) = (Mode.MapOnly, m);
            if (ImGui.IsItemHovered()) SimsWidgets.Tooltip($"{m} (background art; lots show their swatch instead)");
        }
        if (SimsWidgets.Toggle("Grass brush", _mode == Mode.Grass)) _mode = Mode.Grass;
        if (ImGui.IsItemHovered()) SimsWidgets.Tooltip("Turns each swatch's bare texture into its grass texture; Shift does the opposite.");

        SimsWidgets.NextColumn();
        SimsWidgets.Header("Options");
        ImGui.Checkbox("Slopes only", ref _slopesOnly);
        if (ImGui.IsItemHovered()) SimsWidgets.Tooltip("Paint only ground steeper than the angle (texture brushes; the grass brush ignores it).");
        ImGui.SetNextItemWidth(-1);
        if (!_slopesOnly) ImGui.BeginDisabled();
        ImGui.SliderFloat("##slope", ref _slopeDegrees, 10, 70, "steeper than %.0f deg");
        if (!_slopesOnly) ImGui.EndDisabled();
        if (ImGui.Button("Auto paint", new Vector2(-1, 0)))
        {
            c.Document.BeginEdit("Auto paint");
            AutoPaint.Apply(c.Nb, new AutoPaint.Options(SnowAbove: _snow ? _snowLine : null));
        }
        if (ImGui.IsItemHovered()) SimsWidgets.Tooltip("Paints the whole map: rock on slopes, sand along the water, grass variation (and snow above the height, if ticked).");
        ImGui.Checkbox("Snow above", ref _snow);
        ImGui.SameLine();
        ImGui.SetNextItemWidth(-1);
        ImGui.DragFloat("##snow", ref _snowLine, 0.2f, 0, 0, "%.1f");
    }

    private static bool ChipButton(string id, Vector4 colour, bool selected)
    {
        if (selected) ImGui.PushStyleColor(ImGuiCol.Border, SimsPalette.Cyan);
        ImGui.PushStyleVar(ImGuiStyleVar.FrameBorderSize, selected ? 3f : 1f);
        bool clicked = ImGui.ColorButton(id, colour, ImGuiColorEditFlags.NoTooltip, new Vector2(28, 28));
        ImGui.PopStyleVar();
        if (selected) ImGui.PopStyleColor();
        return clicked;
    }
}
