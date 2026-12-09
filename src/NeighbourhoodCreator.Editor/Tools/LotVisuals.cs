using System.Numerics;
using NeighbourhoodCreator.Core.Editing;
using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Editor.Tools;

/// <summary>Draws lots and lot previews into the terrain overlay.</summary>
public static class LotVisuals
{
    public static readonly Vector4 Valid = new(0.3f, 0.95f, 0.4f, 1);
    public static readonly Vector4 Warning = new(1f, 0.85f, 0.25f, 1);
    public static readonly Vector4 Invalid = new(1f, 0.3f, 0.25f, 1);

    public static readonly Vector4 Residential = new(0.3f, 0.95f, 0.4f, 1);
    public static readonly Vector4 Community = new(0.3f, 0.6f, 1f, 1);

    public static Vector4 StatusColor(LotPlacement p) =>
        !p.IsValid ? Invalid : p.Issues.Count > 0 ? Warning : Valid;

    /// <summary>A lot's border colour: residential green, community blue.</summary>
    public static Vector4 KindColor(Lot lot) => lot.Kind == LotKind.Community ? Community : Residential;

    public static void DrawPlacement(ToolContext c, LotPlacement p) =>
        DrawLot(c, p.Candidate, StatusColor(p), selected: true);

    /// <summary>
    /// The lot's area tinted by <paramref name="status"/> where it has a problem (else by its kind), bordered in its
    /// kind's colour.
    /// </summary>
    public static void DrawLot(ToolContext c, Lot lot, Vector4 status, bool selected)
    {
        var o = c.Scene.Overlay;
        var color = KindColor(lot);
        var fill = status == Valid ? color : status;
        o.FillRect(c.Nb, lot.Editable, fill with { W = selected ? 0.28f : 0.16f }, 4);
        foreach (var strip in lot.RoadStrips)
            o.FillRect(c.Nb, strip, new Vector4(0.1f, 0.1f, 0.1f, selected ? 0.25f : 0.12f), 11);
        // The editable area is the lot's border in the game; the whole lot with its road strip and
        // margins is never drawn there, and may overlap neighbours, so it is only shown for the selected lot.
        if (selected)
            o.OutlineRect(c.Nb, lot.Footprint, color with { W = 0.55f });
        o.OutlineRect(c.Nb, lot.Editable, color with { W = selected ? 1f : 0.85f });
    }

    public static void DrawAll(ToolContext c)
    {
        var selected = c.Selection.LotId;
        foreach (var lot in c.Nb.Lots)
        {
            var eval = c.LotStatus.Get(c.Nb, lot);
            DrawLot(c, lot, StatusColor(eval), lot.Id == selected);
        }
    }
}
