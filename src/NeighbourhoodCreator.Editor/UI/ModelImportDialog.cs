using System.Numerics;
using Hexa.NET.ImGui;
using NeighbourhoodCreator.Editor.Editor;
using NeighbourhoodCreator.Editor.Rendering;
using NeighbourhoodCreator.Editor.Tools;
using NeighbourhoodCreator.Editor.UI.Theme;
using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Editor.UI;

/// <summary>
/// Imports an OBJ model into the map as a custom prop: reads the OBJ with its MTL and textures (<see cref="ObjFileSet"/>),
/// asks for its scale and up axis in a small modal, then adds it to the map (one undo step) and picks it in the Props
/// tool. Problems go to the status line; nothing is imported from a model that cannot be drawn.
/// </summary>
public sealed class ModelImportDialog
{
    private const string Title = "Import model";

    /// <summary>Quick scales: tiles per unit of common modelling units (a tile is about a metre).</summary>
    private static readonly (string Label, float TilesPerUnit)[] Units =
        [("Metres", 1f), ("Centimetres", 0.01f), ("Feet", 0.3048f), ("Inches", 0.0254f)];

    private readonly Action<string> _report;
    private ObjFileSet? _files;
    private bool _opened;
    private string _name = "";
    private float _tilesPerUnit = 1;
    private ModelUpAxis _up = ModelUpAxis.Y;

    /// <param name="report">Shows the outcome on the status line.</param>
    public ModelImportDialog(Action<string> report) => _report = report;

    /// <summary>Reads the OBJ and its files, then shows the dialog (a failure goes to the status line).</summary>
    public void Begin(string objPath)
    {
        if (Read(objPath, _report) is not { } files) return;
        (_files, _opened, _name, _tilesPerUnit, _up) = (files, false, files.Name, 1, ModelUpAxis.Y);
    }

    /// <summary>The OBJ's files, or null (reported) when they cannot be read.</summary>
    public static ObjFileSet? Read(string objPath, Action<string> report)
    {
        try
        {
            return ObjFileSet.Read(objPath);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            report($"Error: cannot import {Path.GetFileName(objPath)}: {e.Message}");
            return null;
        }
    }

    /// <summary>
    /// Adds the model to the map as one undo step, under a free id made from <paramref name="name"/>. Null (reported)
    /// when the model has nothing to draw.
    /// </summary>
    public static CustomModel? Import(EditorDocument doc, ObjFileSet files, string name, float tilesPerUnit, ModelUpAxis up, Action<string> report)
    {
        name = name.Trim().Length > 0 ? name.Trim() : files.Name;
        var model = files.ToModel(doc.Neighbourhood.CustomModels.UniqueId(name), name, tilesPerUnit, up);
        if (MapPropModels.Parts(model.Type) is null)
        {
            report($"Error: {files.ObjFile} has no faces that can be drawn.");
            return null;
        }
        doc.BeginEdit("Import model");
        doc.Neighbourhood.CustomModels.Add(model);
        report(files.Missing.Count == 0 ? $"Imported {name}" : $"Imported {name}; not found: {string.Join(", ", files.Missing)}");
        return model;
    }

    /// <summary>The modal, while a model waits to be imported; call once per frame from the UI pass.</summary>
    public void Draw(ToolContext c, ToolManager tools)
    {
        if (_files is not { } files) return;
        if (!_opened)
        {
            ImGui.OpenPopup(Title);
            _opened = true;
        }
        var vp = ImGui.GetMainViewport();
        ImGui.SetNextWindowPos(vp.Pos + vp.Size * 0.5f, ImGuiCond.Always, new Vector2(0.5f, 0.5f));
        if (!ImGui.BeginPopupModal(Title, ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoMove))
        {
            _files = null;
            return;
        }

        ImGui.SetNextItemWidth(240f);
        ImGui.InputText("Name", ref _name, 64);
        ImGui.SetNextItemWidth(110f);
        ImGui.DragFloat("##scale", ref _tilesPerUnit, 0.005f, 0.0001f, 1000f, "%.4g");
        _tilesPerUnit = Math.Clamp(_tilesPerUnit, 0.0001f, 1000f);
        if (ImGui.IsItemHovered()) SimsWidgets.Tooltip("Tiles per model unit. A tile is about a metre.");
        ImGui.SameLine();
        ImGui.SetNextItemWidth(120f);
        if (ImGui.BeginCombo("Scale", Units.FirstOrDefault(u => u.TilesPerUnit == _tilesPerUnit).Label ?? "Custom"))
        {
            foreach (var (label, value) in Units)
                if (ImGui.Selectable(label, value == _tilesPerUnit)) _tilesPerUnit = value;
            ImGui.EndCombo();
        }
        if (ImGui.IsItemHovered()) SimsWidgets.Tooltip("The unit the model was made in.");
        if (ImGui.RadioButton("Y up", _up == ModelUpAxis.Y)) _up = ModelUpAxis.Y;
        ImGui.SameLine();
        if (ImGui.RadioButton("Z up", _up == ModelUpAxis.Z)) _up = ModelUpAxis.Z;
        if (ImGui.IsItemHovered()) SimsWidgets.Tooltip("Z up: CAD and some exporters. Most OBJ files are Y up.");

        var size = files.Size(_tilesPerUnit, _up);
        ImGui.TextDisabled($"{size.X:0.#} x {size.Z:0.#} tiles, {size.Y:0.#} high");
        if (files.Missing.Count > 0)
        {
            UiText.Colored(SimsPalette.Bad, $"{files.Missing.Count} file{(files.Missing.Count == 1 ? "" : "s")} not found");
            if (ImGui.IsItemHovered()) SimsWidgets.Tooltip("Not next to the OBJ:\n" + string.Join("\n", files.Missing));
        }

        if (ImGui.Button("Import"))
        {
            _files = null;
            ImGui.CloseCurrentPopup();
            if (Import(c.Document, files, _name, _tilesPerUnit, _up, _report) is { } model)
            {
                tools.Activate(tools.Get<PropsTool>(), c);
                tools.Get<PropsTool>().Choose(model.Id);
            }
        }
        ImGui.SameLine();
        if (ImGui.Button("Cancel") || ImGui.IsKeyPressed(ImGuiKey.Escape))
        {
            _files = null;
            ImGui.CloseCurrentPopup();
        }
        ImGui.EndPopup();
    }
}
