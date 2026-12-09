using System.Numerics;
using NeighbourhoodCreator.Editor.Editor;
using NeighbourhoodCreator.Editor.Rendering;
using NeighbourhoodCreator.Core.Editing;
using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Editor.Tools;

/// <summary>Everything a tool may read or touch during one frame.</summary>
public sealed class ToolContext
{
    public required EditorDocument Document { get; init; }
    public required SceneRenderer Scene { get; init; }
    public required LotPlacer LotPlacer { get; init; }
    public required EditorSelection Selection { get; init; }
    public required LotStatusCache LotStatus { get; init; }
    public PropConflictCache PropConflicts { get; } = new();
    /// <summary>Asks for an OBJ file to import into the map (the native dialog runs from the UI pass).</summary>
    public required Action PromptImportModel { get; init; }
    /// <summary>Terrain point under the cursor, if any.</summary>
    public Vector3? Hit { get; set; }
    /// <summary>The ray from the camera through the cursor (for moving things off the ground, e.g. along an axis).</summary>
    public NeighbourhoodCreator.Core.Geometry.Ray? CursorRay { get; set; }
    /// <summary>The camera this frame, and the cursor in window points (for GPU picking).</summary>
    public System.Numerics.Matrix4x4 ViewProjection { get; set; }
    public Vector2 Cursor { get; set; }
    public Vector2 Viewport { get; set; }
    public float DeltaTime { get; set; }
    public bool Shift { get; set; }
    public bool Ctrl { get; set; }

    public Neighbourhood Nb => Document.Neighbourhood;
    public Vector2? Ground => Hit is { } h ? new Vector2(h.X, h.Z) : null;
}

/// <summary>Editor-wide selection: a lot, or a map prop (never both).</summary>
public sealed class EditorSelection
{
    private Guid? _lotId;
    private Decoration? _prop;
    private int _propIndex = -1;

    public Guid? LotId
    {
        get => _lotId;
        set
        {
            _lotId = value;
            if (value is not null) ClearProp();
        }
    }

    public Lot? Lot(Neighbourhood nb) => LotId is { } id ? nb.Lots.FirstOrDefault(l => l.Id == id) : null;

    /// <summary>Selects the prop at <paramref name="index"/> in the decoration list (clears the lot selection).</summary>
    public void SelectProp(Neighbourhood nb, int index)
    {
        _prop = nb.Decorations.Items[index];
        _propIndex = index;
        _lotId = null;
    }

    public void ClearProp()
    {
        _prop = null;
        _propIndex = -1;
    }

    /// <summary>
    /// Index of the selected prop, or -1. Decorations have no ids, so the selection remembers the prop itself and
    /// finds it again when the list changed (undo, other edits); it is dropped when the prop is gone.
    /// </summary>
    public int PropIndex(Neighbourhood nb)
    {
        if (_prop is not { } p) return -1;
        var items = nb.Decorations.Items;
        if (_propIndex >= 0 && _propIndex < items.Count && items[_propIndex] == p) return _propIndex;
        for (int i = 0; i < items.Count; i++)
            if (items[i] == p) return _propIndex = i;
        ClearProp();
        return -1;
    }

    /// <summary>Replaces the selected prop (moved, turned, scaled) and keeps it selected.</summary>
    public void UpdateProp(Neighbourhood nb, Decoration changed)
    {
        int i = PropIndex(nb);
        if (i < 0) return;
        nb.Decorations.Replace(i, changed);
        _prop = changed;
    }
}

/// <summary>An interactive editing tool. Primary mouse button drives it; Shift is the alternate action.</summary>
public interface ITool
{
    string Name { get; }
    /// <summary>Glyph on the tool's round button.</summary>
    UI.Theme.Icon Icon { get; }
    /// <summary>One-line help shown in the status bar.</summary>
    string Hint { get; }

    void OnPress(ToolContext c) { }
    void OnDrag(ToolContext c) { }
    void OnRelease(ToolContext c) { }
    /// <summary>Called every frame (hover previews, overlays).</summary>
    void Update(ToolContext c) { }
    /// <summary>ImGui controls for the tool's options, laid out horizontally in the bottom control panel.</summary>
    void DrawSettings(ToolContext c);
    void Deactivate(ToolContext c) { }
}
