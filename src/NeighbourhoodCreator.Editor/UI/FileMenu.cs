using Hexa.NET.ImGui;
using NeighbourhoodCreator.Editor.Editor;
using NeighbourhoodCreator.Editor.UI.Theme;

namespace NeighbourhoodCreator.Editor.UI;

/// <summary>
/// New / open / save / bake / image export, shown as a popup under the banner's folder button. Items that need a path
/// queue a native dialog, which <see cref="RunPendingDialog"/> shows from the frame's UI pass: never from inside a
/// menu or an input callback.
/// </summary>
public sealed class FileMenu
{
    private readonly IEditorCommands _cmd;
    private readonly Action<string> _report;
    private Action? _pendingDialog;

    /// <param name="report">Shows a dialog failure on the status line.</param>
    public FileMenu(IEditorCommands cmd, Action<string> report)
    {
        _cmd = cmd;
        _report = report;
    }

    /// <summary>Menu items; call between BeginPopup/EndPopup.</summary>
    public void DrawItems(EditorDocument doc)
    {
        if (ImGui.BeginMenu("New flat map"))
        {
            foreach (var region in Core.Generation.RegionNeighbourhood.Available.Prepend(Core.Model.NeighbourhoodRegion.OldTown))
                if (ImGui.MenuItem(Core.Model.RegionInfo.DisplayName(region))) _cmd.NewFlat(region);
            ImGui.EndMenu();
        }
        if (ImGui.MenuItem("New Unleashed map (Old Town)")) _cmd.NewDemo();
        ImGui.Separator();
        if (ImGui.MenuItem("Open...", "Cmd+O")) PromptOpen(doc);
        if (ImGui.MenuItem("Save", "Cmd+S")) Save(doc);
        if (ImGui.MenuItem("Save as...")) PromptSave(doc);
        ImGui.Separator();
        DrawExportItems(doc);
        ImGui.Separator();
        if (ImGui.MenuItem("Save screenshot..."))
            Queue(() => FileDialogs.Save(Png, DefaultDir(doc), "screenshot.png"), _cmd.Screenshot);
    }

    public void DrawExportItems(EditorDocument doc)
    {
        if (ImGui.MenuItem("Copy map image", "Cmd+Shift+C")) _cmd.CopyMapImage();
        SimsWidgets.Tooltip("The final 800 x 600 map, as Bake writes it.");
        if (ImGui.MenuItem("Bake background image..."))
            Queue(() => FileDialogs.Save(BackgroundImage, DefaultDir(doc), "neighbourhood.bmp"), _cmd.BakeImage);
        if (ImGui.MenuItem("Export background + animation frames..."))
            Queue(() => FileDialogs.PickFolder(DefaultDir(doc)),
                dir => ConfirmOverwrite(dir, Directory.EnumerateFiles(dir, "neighborhoodul*.jpg"), _cmd.ExportBackground));
    }

    // An export waiting for "Overwrite?" to be answered: what it would replace, and the export itself.
    private (string Folder, int Files, Action Export)? _confirm;
    private bool _confirmOpened;

    /// <summary>Exports at once into a folder without the files it writes; otherwise asks first.</summary>
    private void ConfirmOverwrite(string folder, IEnumerable<string> existing, Action<string> export)
    {
        int count = existing.Count();
        if (count == 0) export(folder);
        else (_confirm, _confirmOpened) = ((folder, count, () => export(folder)), false);
    }

    /// <summary>The "Overwrite?" box for an export into a folder that already has its files.</summary>
    private void DrawConfirm()
    {
        if (_confirm is not { } c) return;
        if (!_confirmOpened)
        {
            ImGui.OpenPopup("Overwrite files?");
            _confirmOpened = true;
        }
        var vp = ImGui.GetMainViewport();
        ImGui.SetNextWindowPos(vp.Pos + vp.Size * 0.5f, ImGuiCond.Always, new System.Numerics.Vector2(0.5f, 0.5f));
        if (!ImGui.BeginPopupModal("Overwrite files?", ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoMove))
        {
            _confirm = null;
            return;
        }
        ImGui.TextUnformatted($"{c.Files} file{(c.Files == 1 ? "" : "s")} in {Path.GetFileName(c.Folder.TrimEnd('/', '\\'))} will be replaced.");
        if (ImGui.Button("Overwrite"))
        {
            _confirm = null;
            ImGui.CloseCurrentPopup();
            c.Export();
        }
        ImGui.SameLine();
        if (ImGui.Button("Cancel") || ImGui.IsKeyPressed(ImGuiKey.Escape))
        {
            _confirm = null;
            ImGui.CloseCurrentPopup();
        }
        ImGui.EndPopup();
    }

    private (EditorDocument Doc, Action Quit, bool Opened)? _quit;

    /// <summary>Asks whether to save the map's unsaved changes before <paramref name="quit"/> runs.</summary>
    public void AskBeforeQuit(EditorDocument doc, Action quit) => _quit = (doc, quit, false);

    private void DrawQuitPrompt()
    {
        if (_quit is not { } q) return;
        const string title = "Unsaved changes";
        if (!q.Opened)
        {
            ImGui.OpenPopup(title);
            _quit = q with { Opened = true };
        }
        var vp = ImGui.GetMainViewport();
        ImGui.SetNextWindowPos(vp.Pos + vp.Size * 0.5f, ImGuiCond.Always, new System.Numerics.Vector2(0.5f, 0.5f));
        if (!ImGui.BeginPopupModal(title, ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoMove))
        {
            _quit = null;
            return;
        }
        ImGui.TextUnformatted($"Save changes to {q.Doc.DisplayName} before closing?");
        if (ImGui.Button("Save"))
        {
            _quit = null;
            ImGui.CloseCurrentPopup();
            if (q.Doc.FilePath is null)
                Queue(() => FileDialogs.Save(FileDialogs.Neighbourhood, DefaultDir(q.Doc), DefaultName(q.Doc)), p =>
                {
                    _cmd.Save(p);
                    if (!q.Doc.IsDirty) q.Quit();
                });
            else
            {
                _cmd.Save(null);
                if (!q.Doc.IsDirty) q.Quit();   // a failed save keeps the editor open (its error is shown)
            }
        }
        ImGui.SameLine();
        if (ImGui.Button("Don't save"))
        {
            _quit = null;
            ImGui.CloseCurrentPopup();
            q.Quit();
        }
        ImGui.SameLine();
        if (ImGui.Button("Cancel") || ImGui.IsKeyPressed(ImGuiKey.Escape))
        {
            _quit = null;
            ImGui.CloseCurrentPopup();
        }
        ImGui.EndPopup();
    }

    /// <summary>Shows the queued native dialog, if any, and acts on the picked path; call once per frame.</summary>
    public void RunPendingDialog()
    {
        DrawConfirm();
        DrawQuitPrompt();
        var dialog = _pendingDialog;
        _pendingDialog = null;
        try
        {
            dialog?.Invoke();
        }
        catch (Exception e)
        {
            _report($"File dialog failed: {e.Message}");
        }
    }

    public void PromptOpen(EditorDocument doc) =>
        Queue(() => FileDialogs.Open(FileDialogs.Neighbourhood, DefaultDir(doc)), _cmd.Open);

    public void PromptSave(EditorDocument doc) =>
        Queue(() => FileDialogs.Save(FileDialogs.Neighbourhood, DefaultDir(doc), DefaultName(doc)), p => _cmd.Save(p));

    /// <summary>Asks for an OBJ model and hands its path to <paramref name="import"/>.</summary>
    public void PromptImportModel(EditorDocument doc, Action<string> import) =>
        Queue(() => FileDialogs.Open(ObjModel, DefaultDir(doc)), import);

    public void Save(EditorDocument doc)
    {
        if (doc.FilePath is null) PromptSave(doc);
        else _cmd.Save(null);
    }

    private static readonly FileDialogs.Filter Png = new("PNG image", "png");
    private static readonly FileDialogs.Filter ObjModel = new("OBJ model", "obj");

    /// <summary>The baker picks the format from the extension.</summary>
    private static readonly FileDialogs.Filter BackgroundImage = new("Image", "bmp,jpg,png");

    /// <summary>Queues a dialog; a cancelled one (null path) does nothing.</summary>
    private void Queue(Func<string?> dialog, Action<string> onPicked) =>
        _pendingDialog = () =>
        {
            if (dialog() is { } path) onPicked(path);
        };

    private static string DefaultDir(EditorDocument doc) =>
        doc.FilePath is { } p ? Path.GetDirectoryName(p)! : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

    private static string DefaultName(EditorDocument doc) =>
        doc.FilePath is { } p ? Path.GetFileName(p) : "neighbourhood.nhood";
}
