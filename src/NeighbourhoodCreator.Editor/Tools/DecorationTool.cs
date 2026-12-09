using System.Numerics;
using Hexa.NET.ImGui;
using NeighbourhoodCreator.Editor.UI;
using NeighbourhoodCreator.Editor.UI.Theme;
using NeighbourhoodCreator.Core.Editing;
using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Editor.Tools;

/// <summary>
/// Paints real game plants (the Seasonal Plants set: trees, shrubs, flowers) and rocks. Several plants can be ticked
/// to paint a mix. Plants may go inside lots (border included, never on the road strip) and stand for real objects
/// on the game lot; rocks are map art only. Shift erases. Map props have their own tool (PropsTool).
/// </summary>
public sealed class DecorationTool : BrushTool
{
    private enum Palette { Trees, Shrubs, Flowers, Rocks }

    private readonly ThumbnailGrid _grid = new();
    private readonly DecorationScatter _scatter = new(Environment.TickCount);
    private readonly PlantCatalog _catalog = PlantCatalog.Default;
    private readonly HashSet<uint> _selected = [PlantCatalog.Poplar, PlantCatalog.BeverlyCypress, PlantCatalog.CurbTree];
    private Palette _palette = Palette.Trees;
    private DecorationKind _rock = DecorationKind.Boulder;
    private float _density = 5;
    private float _minScale = 0.8f, _maxScale = 1.3f;

    public DecorationTool()
    {
        Radius = 18;
        Strength = 0.6f;
    }

    public override string Name => "Decorate";
    public override Icon Icon => Icon.Tree;
    public override string Hint => "Drag to plant. Shift: erase.";
    protected override string UndoLabel => _palette == Palette.Rocks ? "Place rocks" : "Plant";
    protected override Vector4 RingColor => new(0.3f, 0.9f, 0.35f, 0.9f);
    protected override int OptionColumns => 2;
    // The catalogue gets about half the panel.
    protected override float[] OptionWeights => [2.2f, 1f];

    private IReadOnlyList<DecorationScatter.Settings> Choices()
    {
        if (_palette == Palette.Rocks)
            return [new DecorationScatter.Settings(_rock, _density, _minScale, _maxScale, DecorationScatter.SpacingFor(_rock))];
        return _selected.Select(_catalog.Find).OfType<PlantType>()
            .Select(p => DecorationScatter.Settings.ForPlant(p, _density, _minScale, _maxScale)).ToList();
    }

    /// <summary>Opens a palette by name (command line: --tool decorate:props).</summary>
    public void ShowPalette(string name)
    {
        if (Enum.TryParse<Palette>(name, ignoreCase: true, out var p)) _palette = p;
    }

    protected override void Apply(ToolContext c)
    {
        var g = c.Ground!.Value;
        if (c.Shift)
        {
            // Erasing plants leaves props alone: they have their own tool.
            float r = Radius * Strength + 1;
            c.Nb.Decorations.RemoveWhere(d => !d.IsProp && (d.X - g.X) * (d.X - g.X) + (d.Z - g.Y) * (d.Z - g.Y) <= r * r);
            return;
        }
        _scatter.Scatter(c.Nb, g.X, g.Y, Radius, Choices(), c.DeltaTime * Strength * 2);
    }

    protected override void DrawOptions(ToolContext c)
    {
        foreach (var p in Enum.GetValues<Palette>())
        {
            if (SimsWidgets.Toggle(p.ToString(), _palette == p, new Vector2(54, 0))) _palette = p;
            ImGui.SameLine();
        }
        ImGui.NewLine();
        if (_palette == Palette.Rocks)
        {
            if (SimsWidgets.Toggle("Small rocks", _rock == DecorationKind.Rock)) _rock = DecorationKind.Rock;
            ImGui.SameLine();
            if (SimsWidgets.Toggle("Boulders", _rock == DecorationKind.Boulder)) _rock = DecorationKind.Boulder;
            ImGui.TextDisabled("Map art only: rocks stay off lots.");
        }
        else DrawPlantList(c);

        SimsWidgets.NextColumn();
        SimsWidgets.Header(_palette == Palette.Rocks ? "Scatter" : $"Scatter ({_selected.Count} ticked)");
        if (_palette != Palette.Rocks)
        {
            bool none = _selected.Count == 0;   // read once: the click empties the set between Begin and End
            if (none) ImGui.BeginDisabled();
            if (ImGui.Button("Deselect all")) _selected.Clear();
            if (none) ImGui.EndDisabled();
        }
        ImGui.SliderFloat("Density", ref _density, 0.5f, 60, "%.1f / 100 tiles²");
        ImGui.DragFloatRange2("Scale", ref _minScale, ref _maxScale, 0.01f, 0.3f, 3f);
        int onLots = c.Nb.Decorations.Items.Count(d => d.Plant != 0 && DecorationScatter.LotAt(c.Nb, d.X, d.Z) is not null);
        ImGui.TextUnformatted($"{c.Nb.Decorations.Items.Count} decorations, {onLots} on lots");
        if (ImGui.Button("Clear plants from lots"))
        {
            c.Document.BeginEdit("Clear plants from lots");
            c.Nb.Decorations.RemoveWhere(d => !d.IsProp && DecorationScatter.LotAt(c.Nb, d.X, d.Z) is not null);
        }
    }

    private void DrawPlantList(ToolContext c)
    {
        var category = _palette switch { Palette.Trees => PlantCategory.Tree, Palette.Shrubs => PlantCategory.Shrub, _ => PlantCategory.Flower };
        if (_grid.Begin("##plants"))
        {
            foreach (var p in _catalog.In(category))
            {
                bool on = _selected.Contains(p.Guid);
                // Click toggles: tick several plants to paint a mix of them.
                if (_grid.Cell($"##{p.Guid:X8}", p.ShortName, c.Scene.Decorations.PlantThumbnail(p.Guid), on,
                        $"{p.Name}\n{p.Source} ({p.File})\nGUID 0x{p.Guid:X8}\n{(on ? "Ticked: click to leave it out" : "Click to paint it too")}"))
                {
                    if (on) _selected.Remove(p.Guid);
                    else _selected.Add(p.Guid);
                }
            }
        }
        _grid.End();
    }
}
