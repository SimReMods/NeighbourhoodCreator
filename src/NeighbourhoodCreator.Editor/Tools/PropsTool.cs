using System.Numerics;
using Hexa.NET.ImGui;
using NeighbourhoodCreator.Core.Model;
using NeighbourhoodCreator.Editor.UI.Theme;
using NeighbourhoodCreator.Core.Editing;

namespace NeighbourhoodCreator.Editor.Tools;

/// <summary>
/// Places map props (water towers, sound stages, the ferry…) from a picture catalogue, one per click; Shift-click
/// removes the prop under the cursor. Placed props are selected, moved, turned and scaled with the Select tool.
/// Kept apart from the Decorate tool, which paints plants and rocks with a brush.
/// </summary>
public sealed class PropsTool : ITool
{
    private readonly PropPalette _palette = new();
    // The prop placed by the current press, turned towards the cursor while the button is held.
    private Decoration? _placing;
    private Vector2 _pressGround;
    // The cursor's direction from the press point when the turn began (null until the drag is long enough).
    private float? _turnFrom;

    public string Name => "Props";
    public Icon Icon => Icon.Prop;
    public string Hint => "Click to place, drag to turn. Shift-click: remove.";

    /// <summary>Picks the prop to place by id (e.g. a model just imported).</summary>
    public void Choose(string id) => _palette.Choose(id);

    public void Update(ToolContext c)
    {
        _palette.HandleKeys();
        c.PropConflicts.DrawAll(c);
        // No ghost while a placed prop is being turned: the prop itself shows the angle.
        c.Scene.Decorations.Preview = _placing is null && c.Ground is { } g && !c.Shift ? _palette.Ghost(c.Nb, g) : null;
        // Shift: show which prop a click would remove.
        if (c.Shift && c.Ground is not null && PropPicker.IndexAt(c) is >= 0 and var i)
            PropInspector.DrawBox(c, c.Nb.Decorations.Items[i], SimsPalette.Bad);
    }

    public void OnPress(ToolContext c)
    {
        if (c.Ground is not { } g) return;
        if (c.Shift && PropPicker.IndexAt(c) < 0) return;
        c.Document.BeginEdit(c.Shift ? "Remove prop" : "Place prop");
        int before = c.Nb.Decorations.Items.Count;
        _palette.Click(c, g);
        if (!c.Shift && c.Nb.Decorations.Items.Count > before)
        {
            _placing = c.Nb.Decorations.Items[^1];
            _pressGround = g;
            _turnFrom = null;
        }
    }

    /// <summary>
    /// While the button is held, the new prop turns by as much as the cursor sweeps round the press point, starting
    /// from its current angle; the angle is kept for the next props.
    /// </summary>
    public void OnDrag(ToolContext c)
    {
        if (_placing is not { } p || c.Ground is not { } g) return;
        var d = g - _pressGround;
        if (d.Length() < 1.5f) return;   // a plain click keeps the current angle
        int i = c.Nb.Decorations.Items.Count - 1;
        if (i < 0 || c.Nb.Decorations.Items[i] != p) { _placing = null; return; }
        float angle = MathF.Atan2(-d.Y, -d.X);
        _turnFrom ??= angle - p.Rotation;
        _palette.Rotation = angle - _turnFrom.Value;
        _placing = p with { Rotation = _palette.Rotation };
        c.Nb.Decorations.Replace(i, _placing.Value);
    }

    public void OnRelease(ToolContext c) => _placing = null;

    public void DrawSettings(ToolContext c)
    {
        if (!SimsWidgets.BeginColumns("props", [2.4f, 1f])) return;
        SimsWidgets.NextColumn();
        _palette.DrawList(c);
        SimsWidgets.NextColumn();
        _palette.DrawOptions(c);
        SimsWidgets.EndColumns();
    }

    public void Deactivate(ToolContext c)
    {
        c.Scene.Decorations.Preview = null;
        _placing = null;
    }
}
