using NeighbourhoodCreator.Editor.UI;
using NeighbourhoodCreator.Editor.UI.Theme;
using System.Numerics;
using Hexa.NET.ImGui;
using NeighbourhoodCreator.Core.Editing;
using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Editor.Tools;

/// <summary>Places square lots snapped to roads (the lot's road strip lies on a road cell). Selecting and moving is the hand's job.</summary>
public sealed class LotTool : ITool
{
    private int _size = 41;
    private LotKind _kind = LotKind.Residential;
    private LotPlacement? _preview;

    public string Name => "Lots";
    public Icon Icon => Icon.Lot;
    public string Hint => "Hover near a road to snap, click to assign. Ctrl: off road corners.";

    public void Update(ToolContext c)
    {
        SizeKeys();
        _preview = null;
        if (c.Ground is not { } g) return;
        _preview = SnapToBlock(c, g);
        if (_preview is not null) LotVisuals.DrawPlacement(c, _preview);
    }

    // The last snap, reused while nothing it depends on changed (snapping big lots is costly).
    private (int X, int Z, int Size, bool Fit, LotKind Kind, bool Ctrl, Neighbourhood Nb, int Roads, int Lots, int Terrain)? _snapKey;
    // "Fit block": the size comes from the block under the cursor instead of the chosen size.
    private bool _fitBlock;
    private LotPlacement? _snapResult;

    /// <summary>
    /// The lot at the chosen size, snapped to the road nearest the cursor; with "Fit block", the size that fills the
    /// block under the cursor instead, with the most road sides first (up to all four: a lot spanning a whole block, its
    /// road strips on every road around it), then the largest.
    /// </summary>
    private LotPlacement? SnapToBlock(ToolContext c, System.Numerics.Vector2 g)
    {
        var nb = c.Nb;
        var key = ((int)g.X, (int)g.Y, _size, _fitBlock, _kind, c.Ctrl, nb, nb.Roads.Version, nb.LotsVersion, nb.Terrain.Version);
        if (_snapKey == key) return _snapResult;
        _snapKey = key;

        LotPlacement? Try(int size) =>
            c.LotPlacer.Snap(nb, g, RegionInfo.NewLot(nb.Settings.Region, -1, size, _kind), preferCorners: !c.Ctrl);
        if (!_fitBlock) return _snapResult = Try(_size);
        LotPlacement? best = null;
        foreach (int size in BlockSizes(nb, g).Where(s => s >= LotSizes.Min && s <= LotSizes.Max))
        {
            if (Try(size) is not { IsValid: true } p || !p.Candidate.Buildable.Contains(g.X, g.Y)) continue;
            int edges = p.Candidate.RoadEdges.Count();
            if (best is null || edges > best.Candidate.RoadEdges.Count() ||
                (edges == best.Candidate.RoadEdges.Count() && size > best.Candidate.Size)) best = p;
        }
        // No exact fit (open ground, or a block bigger than the largest lot): the largest lot that fits here.
        for (int size = LotSizes.Max; best is null && size >= LotSizes.Min; size -= 2)
            if (Try(size) is { IsValid: true } p && p.Candidate.Buildable.Contains(g.X, g.Y)) best = p;
        return _snapResult = best;
    }

    /// <summary>[ / ] make the new lot a tile smaller / larger (repeating while held); Shift+[ / ] jump to the
    /// previous / next preset size. Either leaves "Fit block".</summary>
    private void SizeKeys()
    {
        var io = ImGui.GetIO();
        if (io.WantTextInput) return;
        int step = (ImGui.IsKeyPressed(ImGuiKey.RightBracket, true) ? 1 : 0) - (ImGui.IsKeyPressed(ImGuiKey.LeftBracket, true) ? 1 : 0);
        if (step == 0) return;
        if (io.KeyShift)
        {
            var presets = LotSizes.Presets;
            _size = step > 0 ? presets.FirstOrDefault(s => s > _size, presets[^1]) : presets.LastOrDefault(s => s < _size, presets[0]);
        }
        else _size = Math.Clamp(_size + step, LotSizes.Min, LotSizes.Max);
        _fitBlock = false;
    }

    /// <summary>
    /// The lot sizes that fill the block under <paramref name="g"/>: its width or depth between the roads around it,
    /// plus one road strip (a road on one side, the far side up to the next road) or two (roads on both sides).
    /// </summary>
    private static IEnumerable<int> BlockSizes(Neighbourhood nb, System.Numerics.Vector2 g)
    {
        var roads = nb.Roads;
        var (cx, cy) = roads.CellAt(g.X, g.Y);
        if (roads.IsRoad(cx, cy)) yield break;
        int Gap(int dx, int dy)
        {
            int a = 0, b = 0;
            while (a < 12 && !roads.IsRoad(cx - dx * (a + 1), cy - dy * (a + 1))) a++;
            while (b < 12 && !roads.IsRoad(cx + dx * (b + 1), cy + dy * (b + 1))) b++;
            // In tiles, from the first free cell's near edge to the last one's far edge (cells need not be equal).
            var first = roads.CellRect(cx - dx * a, cy - dy * a);
            var last = roads.CellRect(cx + dx * b, cy + dy * b);
            return dx != 0 ? last.Right - first.X : last.Bottom - first.Y;
        }
        foreach (int gap in new[] { Gap(1, 0), Gap(0, 1) }.Distinct())
        {
            yield return gap + 2 * Lot.RoadStripDepth;
            yield return gap + Lot.RoadStripDepth;
        }
    }

    public void OnPress(ToolContext c)
    {
        if (_preview is not { IsValid: true } p) return;
        var id = HouseIdPool.NextFree(c.Nb.Lots, c.Nb.Settings.Region);
        if (id is null) return;
        c.Document.BeginEdit("Place lot");
        var lot = RegionInfo.NewLot(c.Nb.Settings.Region, id.Value, p.Candidate.Size, _kind);
        LotPlacer.Commit(c.Nb, p, lot);
        c.Selection.LotId = lot.Id;
    }

    public void DrawSettings(ToolContext c)
    {
        if (!SimsWidgets.BeginColumns("lots", 3)) return;
        SimsWidgets.NextColumn();
        SimsWidgets.Header(_fitBlock ? "New lot: fits the block" : $"New lot: {_size}x{_size}");
        int i = 0;
        foreach (var s in LotSizes.Presets)
        {
            if (SimsWidgets.Toggle($"{s}##size", !_fitBlock && _size == s, new Vector2(40, 0))) (_size, _fitBlock) = (s, false);
            if (++i % 4 != 0) ImGui.SameLine();
        }
        if (SimsWidgets.Toggle("Fit block", _fitBlock)) _fitBlock = !_fitBlock;
        if (ImGui.IsItemHovered())
            SimsWidgets.Tooltip("The size that fills the block under the cursor, with road strips on as many of its roads as fit (up to 4); where nothing fits exactly, the largest lot that fits.");
        if (ImGui.SliderInt("Size", ref _size, LotSizes.Min, LotSizes.Max, "%d tiles")) _fitBlock = false;
        if (ImGui.IsItemHovered()) SimsWidgets.Tooltip("[ / ] a tile smaller / larger, Shift+[ / ] previous / next preset");

        SimsWidgets.NextColumn();
        SimsWidgets.Header("Zoning");
        if (SimsWidgets.Toggle("Residential", _kind == LotKind.Residential)) _kind = LotKind.Residential;
        ImGui.SameLine();
        if (SimsWidgets.Toggle("Community", _kind == LotKind.Community)) _kind = LotKind.Community;
        if (ImGui.Button("Auto-fill all road frontages"))
        {
            c.Document.BeginEdit("Auto-fill lots");
            var added = LotAutoFill.Fill(c.Nb, c.LotPlacer, [_size], _kind);
        }
        StreetNamesEditor.EditButton(c);

        SimsWidgets.NextColumn();
        SimsWidgets.Header($"Preview   ({c.Nb.Lots.Count} of {HouseIdPool.For(c.Nb.Settings.Region).Length} lots)");
        var free = HouseIdPool.NextFree(c.Nb.Lots, c.Nb.Settings.Region);
        ImGui.TextUnformatted(free is null ? "No free house ids left (max 41 lots)." : $"Next house id: {free}");
        if (_preview is not null)
        {
            var r = _preview.MapRect;
            int roads = _preview.Candidate.RoadEdges.Count();
            if (_fitBlock || roads > 1)
                ImGui.TextUnformatted($"{_preview.Candidate.Size}x{_preview.Candidate.Size}, roads on {roads} side{(roads == 1 ? "" : "s")}");
            ImGui.TextUnformatted($"Thumbnail {r.Width:0}x{r.Height:0} px at ({r.X:0}, {r.Y:0})");
            if (_preview.Issues.Count == 0) UiText.Colored(SimsPalette.Good, "Fits. Click to place.");
            foreach (var issue in _preview.Issues)
                UiText.Colored(issue.Severity == LotIssueSeverity.Error ? SimsPalette.Bad : SimsPalette.Warn, issue.Message);
        }
        SimsWidgets.EndColumns();
    }

    public void Deactivate(ToolContext c) => _preview = null;
}
