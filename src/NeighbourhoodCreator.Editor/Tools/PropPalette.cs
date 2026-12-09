using System.Numerics;
using Hexa.NET.ImGui;
using NeighbourhoodCreator.Editor.UI.Theme;
using NeighbourhoodCreator.Core.Editing;
using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Editor.Tools;

/// <summary>
/// The Props tool's palette: picks one map prop (built in, or a model imported into the map), shows it as a ghost
/// under the cursor and places it with a click (Shift-click removes the prop under the cursor). R / Shift+R turn it
/// by 15 degrees. Props are background art only, so they go anywhere: on lots, roads and water too. Also imports
/// models and removes them from the map.
/// </summary>
public sealed class PropPalette
{
    private const float Step = MathF.PI / 12;
    private readonly MapPropCatalog _catalog = MapPropCatalog.Default;
    private string _selected;
    // The imported model waiting for "Remove its placements too?" to be answered.
    private string? _confirmRemove;
    private float _rotation;

    /// <summary>The angle new props are placed at (set by dragging while placing; the slider and R change it too).</summary>
    public float Rotation
    {
        get => _rotation;
        set => _rotation = (value % MathF.Tau + MathF.Tau) % MathF.Tau;
    }
    private float _scaleFactor = 1;

    public PropPalette() => _selected = _catalog.Props.FirstOrDefault()?.Id ?? "";

    public string Selected => _selected;

    /// <summary>Picks a prop by id (e.g. a model just imported).</summary>
    public void Choose(string id) => _selected = id;

    /// <summary>The selected prop's type; the first built-in prop when it is gone (an imported model removed or undone).</summary>
    private MapPropType? Type(Neighbourhood nb)
    {
        if (nb.PropType(_selected) is { } t) return t;
        _selected = _catalog.Props.FirstOrDefault()?.Id ?? "";
        return _catalog.Find(_selected);
    }

    /// <summary>The prop as it would be placed at <paramref name="ground"/>.</summary>
    public Decoration? Ghost(Neighbourhood nb, Vector2 ground) =>
        Type(nb) is { } t ? MapPropPlacer.Create(t, ground.X, ground.Y, _rotation, t.DefaultScale * _scaleFactor) : null;

    /// <summary>Rotation keys; read from ImGui so they work while the cursor is over the map.</summary>
    public void HandleKeys()
    {
        if (ImGui.GetIO().WantTextInput || !ImGui.IsKeyPressed(ImGuiKey.R, false)) return;
        _rotation += ImGui.GetIO().KeyShift ? -Step : Step;
        _rotation = (_rotation % MathF.Tau + MathF.Tau) % MathF.Tau;
    }

    /// <summary>One click: place the selected prop, or with Shift remove the one under the cursor.</summary>
    public void Click(ToolContext c, Vector2 ground)
    {
        if (c.Shift) MapPropPlacer.RemoveAt(c.Nb, ground.X, ground.Y);
        else if (Type(c.Nb) is { } t) MapPropPlacer.Place(c.Nb, t.Id, ground.X, ground.Y, _rotation, t.DefaultScale * _scaleFactor);
    }

    private readonly ThumbnailGrid _grid = new();

    /// <summary>The props as a picture catalogue: the map's imported models first, then grouped by the map they come from.</summary>
    public void DrawList(ToolContext c)
    {
        if (_grid.Begin("##props"))
        {
            var props = c.Nb.CustomModels.Items.Select(m => m.Type).Concat(_catalog.Props).ToList();
            foreach (var group in props.Select(p => p.Group).Distinct())
            {
                _grid.Caption(group);
                foreach (var p in props.Where(p => p.Group == group))
                    if (_grid.Cell($"##{p.Id}", p.Name, c.Scene.Decorations.PropThumbnail(p), p.Id == _selected,
                            $"{p.Name} ({p.Group})\n{p.FootprintX} x {p.FootprintZ} tiles"))
                        _selected = p.Id;
            }
        }
        _grid.End();
    }

    public void DrawOptions(ToolContext c)
    {
        SimsWidgets.Header("Prop");
        float degrees = _rotation * 180 / MathF.PI;
        if (ImGui.SliderFloat("Rotation", ref degrees, 0, 359, "%.0f°")) _rotation = degrees * MathF.PI / 180;
        ImGui.SliderFloat("Scale", ref _scaleFactor, 0.5f, 2f, "%.2f");
        int count = c.Nb.Decorations.Items.Count(d => d.IsProp);
        ImGui.TextUnformatted($"{count} props on the map");
        ImGui.TextDisabled("Map art only: never part of a lot.");
        if (ImGui.Button("Import model...")) c.PromptImportModel();
        if (ImGui.IsItemHovered())
            SimsWidgets.Tooltip("Add an OBJ model with its MTL and textures. It is saved inside the map file, so a shared map brings it along.");
        if (Type(c.Nb)?.Custom is { } model)
        {
            ImGui.SameLine();
            if (ImGui.Button("Remove")) RequestRemove(c, model);
            if (ImGui.IsItemHovered()) SimsWidgets.Tooltip($"Remove the imported model {model.Name} from the map.");
        }
        DrawRemoveConfirm(c);
    }

    /// <summary>Removes an unused model at once; asks first when it is placed on the map.</summary>
    private void RequestRemove(ToolContext c, CustomModel model)
    {
        if (c.Nb.Decorations.Items.Any(d => d.Prop == model.Id))
        {
            _confirmRemove = model.Id;
            ImGui.OpenPopup("Remove model?");
        }
        else Remove(c, model.Id);
    }

    private static void Remove(ToolContext c, string id)
    {
        c.Document.BeginEdit("Remove model");
        c.Nb.Decorations.RemoveWhere(d => d.Prop == id);
        c.Nb.CustomModels.Remove(id);
    }

    private void DrawRemoveConfirm(ToolContext c)
    {
        var vp = ImGui.GetMainViewport();
        ImGui.SetNextWindowPos(vp.Pos + vp.Size * 0.5f, ImGuiCond.Always, new Vector2(0.5f, 0.5f));
        if (!ImGui.BeginPopupModal("Remove model?", ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoMove)) return;
        string id = _confirmRemove ?? "";
        int placed = c.Nb.Decorations.Items.Count(d => d.Prop == id);
        ImGui.TextUnformatted($"{c.Nb.CustomModels.Find(id)?.Name ?? id} stands on the map {placed} time{(placed == 1 ? "" : "s")}.");
        if (ImGui.Button("Remove all"))
        {
            Remove(c, id);
            _confirmRemove = null;
            ImGui.CloseCurrentPopup();
        }
        ImGui.SameLine();
        if (ImGui.Button("Cancel") || ImGui.IsKeyPressed(ImGuiKey.Escape))
        {
            _confirmRemove = null;
            ImGui.CloseCurrentPopup();
        }
        ImGui.EndPopup();
    }
}
