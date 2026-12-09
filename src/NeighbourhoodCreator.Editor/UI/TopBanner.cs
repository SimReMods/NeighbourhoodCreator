using System.Numerics;
using Hexa.NET.ImGui;
using NeighbourhoodCreator.Editor.Editor;
using NeighbourhoodCreator.Editor.Tools;
using NeighbourhoodCreator.Editor.UI.Theme;
using static NeighbourhoodCreator.Editor.UI.Theme.SimsPalette;

namespace NeighbourhoodCreator.Editor.UI;

/// <summary>Display toggles shared by the banner's view menu and the viewport overlays.</summary>
public sealed class ViewOptions
{
    public bool ShowLots { get; set; } = true;
    public bool ShowMapFrame { get; set; } = true;
    public bool ShowThumbnailRects { get; set; }
    /// <summary>The road grid drawn on the terrain while the Roads tool is active (G toggles).</summary>
    public bool ShowGrid { get; set; }
    /// <summary>Show the map in 15-bit colour with ordered dithering, like the game's art (also used by bakes).</summary>
    public bool Dither15 { get; set; }
    /// <summary>Draw every lot as the game will show it: one swatch, its grass, fitted terrain.</summary>
    public bool GamePreview { get; set; }
    /// <summary>The game's "Sims" sign, which it shows on the home and Old Town maps.</summary>
    public bool ShowSimsSign { get; set; } = true;
}

/// <summary>
/// The neighbourhood-screen banner across the top: title on the left, the tools as round blue buttons in the bar,
/// and file / undo / camera buttons on the right.
/// </summary>
public sealed class TopBanner
{
    public const float BannerTop = 6, BannerHeight = 62, ToolRadius = 25, ActionRadius = 21;
    /// <summary>Total height of the banner window (the buttons sit inside the bar).</summary>
    public const float Height = BannerTop + BannerHeight + 6;

    private readonly IEditorCommands _cmd;
    private readonly FileMenu _file;
    private readonly ViewOptions _view;

    public TopBanner(IEditorCommands cmd, FileMenu file, ViewOptions view)
    {
        _cmd = cmd;
        _file = file;
        _view = view;
    }

    public void Draw(ToolContext c, ToolManager tools, Vector2 window)
    {
        ImGui.SetNextWindowPos(Vector2.Zero);
        ImGui.SetNextWindowSize(new Vector2(window.X, Height));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        ImGui.Begin("##banner", ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoBackground | ImGuiWindowFlags.NoMove |
                                ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoBringToFrontOnFocus | ImGuiWindowFlags.NoScrollWithMouse);
        ImGui.PopStyleVar();
        var dl = ImGui.GetWindowDrawList();
        var min = new Vector2(8, BannerTop);
        var max = new Vector2(window.X - 8, BannerTop + BannerHeight);
        // The buttons sit in the bar, centred on it.
        float podY = min.Y + BannerHeight / 2;

        var toolX = ToolPositions(tools.Tools.Count, window.X);
        var actionX = ActionPositions(window.X);
        SimsWidgets.BannerGradient(dl, min, max, BannerHeight / 2);

        DrawTitle(dl, c.Document, min);

        for (int i = 0; i < tools.Tools.Count; i++)
        {
            var t = tools.Tools[i];
            if (SimsWidgets.RoundButton($"##tool{i}", t.Icon, new Vector2(toolX[i], podY), ToolRadius, ReferenceEquals(t, tools.Active), t.Name))
                tools.Activate(t, c);
        }
        DrawActions(c, actionX, podY);
        ImGui.End();
    }

    private void DrawTitle(ImDrawListPtr dl, EditorDocument doc, Vector2 min)
    {
        const string title = "Neighbourhood Creator";
        float y = min.Y + (BannerHeight - SimsFonts.TitleSize) / 2 - 8;
        SimsWidgets.ShadowText(dl, SimsFonts.Title, SimsFonts.TitleSize, new Vector2(min.X + 26, y), Title, title);
        string name = doc.DisplayName + (doc.IsDirty ? " *" : "");
        SimsFonts.Push(SimsFonts.Title);
        float w = ImGui.CalcTextSize(title).X * SimsFonts.TitleSize / ImGui.GetFontSize();
        ImGui.PopFont();
        // The credit under the title, flush with its right end.
        const string credit = "by SimRe";
        float creditSize = SimsFonts.BodySize * 0.85f;
        SimsFonts.Push(SimsFonts.Body);
        float cw = ImGui.CalcTextSize(credit).X * creditSize / ImGui.GetFontSize();
        ImGui.PopFont();
        SimsWidgets.ShadowText(dl, SimsFonts.Body, creditSize, new Vector2(min.X + 26 + w - cw, y + SimsFonts.TitleSize + 1), Text, credit);
        SimsWidgets.ShadowText(dl, SimsFonts.Body, SimsFonts.BodySize, new Vector2(min.X + 26 + w + 14, y + 4), Text, name);
    }

    private void DrawActions(ToolContext c, float[] x, float y)
    {
        var doc = c.Document;
        int i = 0;
        if (SimsWidgets.RoundButton("##file", Icon.Folder, new Vector2(x[i++], y), ActionRadius, ImGui.IsPopupOpen("filemenu"), "File: new, open, save, bake, image export"))
        {
            ImGui.SetNextWindowPos(new Vector2(x[0] - ActionRadius, y + ActionRadius + 8));
            ImGui.OpenPopup("filemenu");
        }
        if (ImGui.BeginPopup("filemenu"))
        {
            _file.DrawItems(doc);
            ImGui.EndPopup();
        }
        if (SimsWidgets.RoundButton("##save", Icon.Save, new Vector2(x[i++], y), ActionRadius, false, "Save (Cmd+S)")) _file.Save(doc);
        if (SimsWidgets.RoundButton("##export", Icon.Export, new Vector2(x[i++], y), ActionRadius, ImGui.IsPopupOpen("exportmenu"), "Bake / export the background image"))
        {
            ImGui.SetNextWindowPos(new Vector2(x[2] - ActionRadius, y + ActionRadius + 8));
            ImGui.OpenPopup("exportmenu");
        }
        if (ImGui.BeginPopup("exportmenu"))
        {
            _file.DrawExportItems(doc);
            ImGui.EndPopup();
        }
        if (SimsWidgets.RoundButton("##undo", Icon.Undo, new Vector2(x[i++], y), ActionRadius, false,
                doc.History.CanUndo ? $"Undo {doc.History.NextUndoLabel} (Cmd+Z)" : "Nothing to undo", doc.History.CanUndo)) doc.Undo();
        if (SimsWidgets.RoundButton("##redo", Icon.Redo, new Vector2(x[i++], y), ActionRadius, false, "Redo (Cmd+Shift+Z)", doc.History.CanRedo)) doc.Redo();
        bool free = _cmd.FreeCameraActive;
        if (SimsWidgets.RoundButton("##cam", free ? Icon.CameraFree : Icon.CameraIso, new Vector2(x[i++], y), ActionRadius, free,
                free ? "Free camera (C switches to the isometric map view)" : "Isometric map view, as in the game (C switches to the free camera)"))
            _cmd.ToggleCamera();
        if (SimsWidgets.RoundButton("##frame", Icon.Frame, new Vector2(x[i++], y), ActionRadius, false, "Frame the map (F)")) _cmd.FrameView();
        if (SimsWidgets.RoundButton("##view", Icon.Eye, new Vector2(x[i++], y), ActionRadius, ImGui.IsPopupOpen("viewmenu"), "What to show"))
        {
            ImGui.SetNextWindowPos(new Vector2(x[^1] - 200, y + ActionRadius + 8));
            ImGui.OpenPopup("viewmenu");
        }
        if (ImGui.BeginPopup("viewmenu"))
        {
            bool lots = _view.ShowLots, frame = _view.ShowMapFrame, thumbs = _view.ShowThumbnailRects, grid = _view.ShowGrid, dither = _view.Dither15;
            if (ImGui.MenuItem("Lots", "", ref lots)) _view.ShowLots = lots;
            if (ImGui.MenuItem("800x600 map frame", "", ref frame)) _view.ShowMapFrame = frame;
            if (ImGui.MenuItem("Thumbnail rectangles", "", ref thumbs)) _view.ShowThumbnailRects = thumbs;
            if (ImGui.MenuItem("Road grid", "G", ref grid)) _view.ShowGrid = grid;
            if (ImGui.MenuItem("15-bit dithered colour", "", ref dither)) _view.Dither15 = dither;
            bool game = _view.GamePreview;
            if (ImGui.MenuItem("Lots as in the game", "", ref game)) _view.GamePreview = game;
            if (ImGui.IsItemHovered())
                SimsWidgets.Tooltip("Lots drawn as the game will show them: one ground swatch each, its grass, and the terrain fitted to the game's limits.");
            bool sign = _view.ShowSimsSign;
            if (ImGui.MenuItem("Sims sign", "", ref sign)) _view.ShowSimsSign = sign;
            if (ImGui.IsItemHovered())
                SimsWidgets.Tooltip("The sign the game adds to the home and Old Town maps. Not part of the map or its background image.");
            ImGui.EndPopup();
        }
    }

    private const int ActionCount = 8;

    private static float[] ToolPositions(int count, float width)
    {
        float spacing = ToolRadius * 2 + 18;
        float start = MathF.Max(400, width * 0.5f - count * spacing / 2);
        return Enumerable.Range(0, count).Select(i => start + i * spacing).ToArray();
    }

    private static float[] ActionPositions(float width)
    {
        float spacing = ActionRadius * 2 + 12;
        float start = width - 40 - (ActionCount - 1) * spacing;
        // a small gap between the document group and the view group
        return Enumerable.Range(0, ActionCount).Select(i => start + i * spacing + (i >= 5 ? 0 : -14)).ToArray();
    }

}
