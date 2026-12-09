using NeighbourhoodCreator.Editor.UI;
using NeighbourhoodCreator.Editor.UI.Theme;
using System.Numerics;
using Hexa.NET.ImGui;
using NeighbourhoodCreator.Core.Editing;
using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Editor.Tools;

/// <summary>Property editors for one lot, split into panel columns, plus the lots list.</summary>
public static class LotInspector
{
    /// <summary>Scrollable list of all lots; clicking a row selects it.</summary>
    public static void DrawList(ToolContext c)
    {
        var nb = c.Nb;
        SimsWidgets.Header($"Lots  {nb.Lots.Count} / {HouseIdPool.For(nb.Settings.Region).Length}");
        var size = new Vector2(0, MathF.Max(40, ImGui.GetContentRegionAvail().Y - 2));
        if (!ImGui.BeginTable("lotlist", 4, ImGuiTableFlags.RowBg | ImGuiTableFlags.ScrollY | ImGuiTableFlags.BordersOuter, size)) return;
        ImGui.TableSetupColumn("Id", ImGuiTableColumnFlags.WidthFixed, 26f);
        ImGui.TableSetupColumn("Name");
        ImGui.TableSetupColumn("Size", ImGuiTableColumnFlags.WidthFixed, 30f);
        ImGui.TableSetupColumn("", ImGuiTableColumnFlags.WidthFixed, 14f);
        foreach (var lot in nb.Lots.OrderBy(l => l.HouseId))
        {
            var st = c.LotStatus.Get(nb, lot);
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            if (ImGui.Selectable($"{lot.HouseId}##{lot.Id}", c.Selection.LotId == lot.Id, ImGuiSelectableFlags.SpanAllColumns))
                c.Selection.LotId = lot.Id;
            if (ImGui.IsItemHovered() && st.Issues.Count > 0) SimsWidgets.Tooltip(string.Join("\n", st.Issues.Select(i => i.Message)));
            ImGui.TableNextColumn();
            ImGui.TextUnformatted(lot.Kind == LotKind.Community ? $"{lot.Name} (C)" : lot.Name);
            ImGui.TableNextColumn();
            ImGui.TextUnformatted(lot.Size.ToString());
            ImGui.TableNextColumn();
            var p = ImGui.GetCursorScreenPos();
            float h = ImGui.GetTextLineHeight();
            ImGui.GetWindowDrawList().AddCircleFilled(p + new Vector2(6, h / 2 + 1), 5, ImGui.GetColorU32(LotVisuals.StatusColor(st)));
            ImGui.Dummy(new Vector2(12, h));
        }
        ImGui.EndTable();
    }

    public static void DrawIdentity(ToolContext c, Lot lot)
    {
        var nb = c.Nb;
        SimsWidgets.Header($"Lot {lot.HouseId}");
        var ids = HouseIdPool.For(nb.Settings.Region).Where(id => id == lot.HouseId || nb.Lots.All(l => l.HouseId != id)).ToArray();
        int idx = Array.IndexOf(ids, lot.HouseId);
        if (ImGui.Combo("House id", ref idx, string.Join('\0', ids) + "\0") && idx >= 0)
        {
            c.Document.BeginEdit("Change house id");
            lot.HouseId = ids[idx];
            nb.MarkLotsChanged();
        }
        string name = lot.Name;
        if (ImGui.InputText("Name", ref name, 64)) { lot.Name = name; nb.MarkLotsChanged(); }
        string desc = lot.Description;
        if (ImGui.InputText("Description", ref desc, 512)) { lot.Description = desc; nb.MarkLotsChanged(); }
        if (SimsWidgets.Toggle("Residential", lot.Kind == LotKind.Residential)) SetKind(c, lot, LotKind.Residential);
        ImGui.SameLine();
        if (SimsWidgets.Toggle("Community", lot.Kind == LotKind.Community)) SetKind(c, lot, LotKind.Community);
        DrawGround(c, lot);
    }

    public static void DrawShape(ToolContext c, Lot lot)
    {
        var nb = c.Nb;
        SimsWidgets.Header("Size");
        int size = lot.Size;
        if (ImGui.SliderInt("Size", ref size, LotSizes.Min, LotSizes.Max, "%d tiles"))
            Resize(c, lot, size, lot.SideMargin, lot.BackMargin);
        StreetNamesEditor.LotCombo(c, lot);
        DrawTerrain(c, lot);
    }

    private static (Guid Lot, int Terrain, int X, int Y, int Size, (float Highest, float Adjusted) Value)? _terrainCache;

    /// <summary>How the ground under the lot will come out in the game, with buttons to match it in the editor.</summary>
    private static void DrawTerrain(ToolContext c, Lot lot)
    {
        var nb = c.Nb;
        if (_terrainCache is not { } t || t.Lot != lot.Id || t.Terrain != nb.Terrain.Version || t.X != lot.TileX || t.Y != lot.TileY || t.Size != lot.Size)
            _terrainCache = t = (lot.Id, nb.Terrain.Version, lot.TileX, lot.TileY, lot.Size, NeighbourhoodCreator.Core.Lots.LotTerrain.Summary(nb, lot));
        var (highest, adjusted) = t.Value;
        ImGui.TextUnformatted(highest < 0.1f ? "Ground: flat in the game" : $"Ground: up to {highest:0.0} tiles above the road");
        if (ImGui.IsItemHovered())
            SimsWidgets.Tooltip("The game lot gets the terrain under it, tamed so it can be built on: at most ~5 tiles high, gentle slopes,\n" +
                                "level terraces, nothing below the road, and road strips, the lot edge and object tiles flat.");
        if (adjusted > 1.5f) UiText.Colored(SimsPalette.Warn, $"The game will reshape it by up to {adjusted:0.0} tiles");
        if (ImGui.Button("Match game")) { c.Document.BeginEdit("Match lot ground to the game"); NeighbourhoodCreator.Core.Lots.LotTerrain.FitToGame(nb, lot); }
        if (ImGui.IsItemHovered()) SimsWidgets.Tooltip("Reshape the ground on this lot to what the game will show.");
        ImGui.SameLine();
        if (ImGui.Button("Level")) { c.Document.BeginEdit("Level lot"); NeighbourhoodCreator.Core.Lots.LotTerrain.Level(nb, lot); }
        if (ImGui.IsItemHovered()) SimsWidgets.Tooltip("Flatten the lot to its road's height.");
    }

    public static void DrawStatus(ToolContext c, Lot lot)
    {
        var nb = c.Nb;
        var eval = c.LotStatus.Get(nb, lot);
        var loc = c.LotPlacer.Layout.LotLocation(nb, lot);
        SimsWidgets.Header("On the map");
        ImGui.TextUnformatted(lot.ExtraRoadEdges.Count == 0
            ? $"Road edge {lot.RoadEdge}, editable {lot.Editable.Width}x{lot.Editable.Height}"
            : $"Corner lot: roads {string.Join(", ", lot.RoadEdges)}, editable {lot.Editable.Width}x{lot.Editable.Height}");
        ImGui.TextUnformatted($"Thumbnail {eval.MapRect.Width:0}x{eval.MapRect.Height:0} px");
        ImGui.TextUnformatted($"Map position {loc.X}, {loc.Y}");
        if (eval.Issues.Count == 0) UiText.Colored(SimsPalette.Good, "Fits the map.");
        foreach (var issue in eval.Issues)
            UiText.Colored(issue.Severity == LotIssueSeverity.Error ? SimsPalette.Bad : SimsPalette.Warn, issue.Message);
        if (ImGui.Button("Delete lot")) Delete(c, lot);
    }

    public static void Delete(ToolContext c, Lot lot)
    {
        c.Document.BeginEdit("Delete lot");
        c.Nb.Lots.Remove(lot);
        c.Nb.MarkLotsChanged();
        if (c.Selection.LotId == lot.Id) c.Selection.LotId = null;
    }

    private static void SetKind(ToolContext c, Lot lot, LotKind kind)
    {
        if (lot.Kind == kind) return;
        c.Document.BeginEdit("Change lot type");
        lot.Kind = kind;
        c.Nb.MarkLotsChanged();
    }

    /// <summary>
    /// The lot's ground in the game: the swatch painted on most of it, so it follows the Paint tool;
    /// warns when other swatches are painted on the lot (a game lot shows one).
    /// </summary>
    private static void DrawGround(ToolContext c, Lot lot)
    {
        var r = Core.Lots.LotGroundResolver.Resolve(c.Nb, lot);
        var shown = GroundSwatches.Get(r.Swatch);
        ImGui.TextUnformatted($"Ground in the game: {shown.Name}");
        if (ImGui.IsItemHovered())
            SimsWidgets.Tooltip("The swatch painted on most of the lot (Paint tool). " +
                                (r.Global52 == 0 ? "The game picks it for this house number anyway (global 52 = 0)."
                                                 : $"The game will use it through global 52 = {r.Global52}."));
        if (r.Others.Count > 0)
        {
            ImGui.PushStyleColor(ImGuiCol.Text, SimsPalette.Warn);
            UI.UiText.Wrapped($"{r.Share:P0} {shown.Name}; also painted: {string.Join(", ", r.Others.Select(o => GroundSwatches.Get(o).Name))}. " +
                              $"The game shows the whole lot as {shown.Name} (those parts keep their grass amount).");
            ImGui.PopStyleColor();
        }
    }

    /// <summary>
    /// The lot drawn as on the map (a diamond), its road strips grey and its editable area green, with a number on each
    /// side for that side's margin. Sides on a road strip keep the strip's depth.
    /// </summary>
    public static void DrawMargins(ToolContext c, Lot lot)
    {
        var nb = c.Nb;
        SimsWidgets.Header("Margins");
        var avail = ImGui.GetContentRegionAvail();
        const float pad = 30f;   // room for the number boxes around the diamond
        var origin = ImGui.GetCursorScreenPos();
        var box = new Vector2(avail.X, MathF.Max(60f, MathF.Min(avail.Y - 4f, avail.X * 0.62f)));
        ImGui.Dummy(box);
        var dl = ImGui.GetWindowDrawList();

        // The lot's corners through the map projection, fitted into the box.
        var f = lot.Footprint;
        Vector2 Map(float x, float z) { var p = nb.Projection.WorldToMap(new System.Numerics.Vector3(x, 0, z)); return new Vector2(p.X, p.Y); }
        Vector2[] Corners(Core.Geometry.RectI r) => [Map(r.X, r.Y), Map(r.Right, r.Y), Map(r.Right, r.Bottom), Map(r.X, r.Bottom)];
        var outer = Corners(f);
        var lo = new Vector2(outer.Min(p => p.X), outer.Min(p => p.Y));
        var hi = new Vector2(outer.Max(p => p.X), outer.Max(p => p.Y));
        float scale = MathF.Min((box.X - 2 * pad) / MathF.Max(1, hi.X - lo.X), (box.Y - 2 * pad) / MathF.Max(1, hi.Y - lo.Y));
        var centre = origin + box / 2;
        Vector2 S(Vector2 m) => centre + (m - (lo + hi) / 2) * scale;
        void Quad(Vector2[] q, uint fill) => dl.AddQuadFilled(S(q[0]), S(q[1]), S(q[2]), S(q[3]), fill);

        Quad(outer, ImGui.GetColorU32(new System.Numerics.Vector4(0.25f, 0.42f, 0.22f, 1)));
        foreach (var strip in lot.RoadStrips) Quad(Corners(strip), ImGui.GetColorU32(new System.Numerics.Vector4(0.36f, 0.36f, 0.38f, 1)));
        var e = lot.Editable;
        if (e.Width > 0 && e.Height > 0) Quad(Corners(e), ImGui.GetColorU32(new System.Numerics.Vector4(0.42f, 0.78f, 0.36f, 1)));
        var border = ImGui.GetColorU32(new System.Numerics.Vector4(0.9f, 0.92f, 1f, 0.9f));
        dl.AddQuad(S(outer[0]), S(outer[1]), S(outer[2]), S(outer[3]), border, 1.5f);

        // A number box beyond the middle of each side, pushed outward from the centre.
        (LotEdge Edge, int A, int B)[] sides = [(LotEdge.MinY, 0, 1), (LotEdge.MaxX, 1, 2), (LotEdge.MaxY, 2, 3), (LotEdge.MinX, 3, 0)];
        foreach (var (edge, a, b) in sides)
        {
            var mid = S((outer[a] + outer[b]) / 2);
            var dir = Vector2.Normalize(mid - centre);
            var at = mid + dir * 16f - new Vector2(19f, 10f);
            ImGui.SetCursorScreenPos(at);
            ImGui.SetNextItemWidth(38f);
            bool road = lot.RoadEdges.Contains(edge);
            int value = lot.EdgeInset(edge);
            if (road) ImGui.BeginDisabled();
            if (ImGui.DragInt($"##margin{edge}", ref value, 0.15f, 0, lot.Size / 2 - 2) && !road)
                SetMargin(c, lot, edge, value);
            if (ImGui.IsItemActivated() && !road) c.Document.BeginEdit("Change margins");
            if (road) ImGui.EndDisabled();
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                SimsWidgets.Tooltip(road ? "Road strip: 11 tiles, fixed." : "Margin on this side, in tiles (drag or double-click to type).");
        }
        ImGui.SetCursorScreenPos(origin + new Vector2(0, box.Y));
        ImGui.Dummy(Vector2.Zero);
    }

    /// <summary>Sets one side's margin, keeping the others (stored relative to the road edge).</summary>
    private static void SetMargin(ToolContext c, Lot lot, LotEdge edge, int value)
    {
        var m = new int[4];
        foreach (var side in Enum.GetValues<LotEdge>()) m[Lot.RelativeIndex(side, lot.RoadEdge)] = lot.EdgeInset(side);
        m[Lot.RelativeIndex(edge, lot.RoadEdge)] = value;
        var before = lot.Margins;
        lot.Margins = m;
        if (lot.Editable.Width < 4 || lot.Editable.Height < 4) lot.Margins = before;   // keep some editable ground
        c.Nb.MarkLotsChanged();
    }

    /// <summary>Resizes in place, keeping the road strip on the same road (re-anchored on the road edge).</summary>
    private static void Resize(ToolContext c, Lot lot, int size, int side, int back)
    {
        var candidate = lot.Clone();
        int delta = size - lot.Size;
        candidate.Size = size;
        candidate.SideMargin = side;
        candidate.BackMargin = back;
        // Keep the road edge where it is and the lot centred along the road.
        switch (lot.RoadEdge)
        {
            case LotEdge.MinY: candidate.TileX -= delta / 2; break;
            case LotEdge.MaxY: candidate.TileX -= delta / 2; candidate.TileY -= delta; break;
            case LotEdge.MinX: candidate.TileY -= delta / 2; break;
            case LotEdge.MaxX: candidate.TileY -= delta / 2; candidate.TileX -= delta; break;
        }
        candidate.ExtraRoadEdges = LotPlacer.DetectExtraEdges(c.Nb.Roads, candidate);
        var eval = c.LotPlacer.Evaluate(c.Nb, candidate, lot);
        c.Document.BeginEdit("Resize lot");
        LotPlacer.Commit(c.Nb, eval, lot);
    }
}
