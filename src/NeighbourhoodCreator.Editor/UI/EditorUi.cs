using System.Numerics;
using NeighbourhoodCreator.Editor.Cameras;
using NeighbourhoodCreator.Editor.Editor;
using NeighbourhoodCreator.Editor.Tools;

namespace NeighbourhoodCreator.Editor.UI;

/// <summary>Composes the editor's screen: top banner with tool buttons, bottom control panel and viewport overlays.</summary>
public sealed class EditorUi
{
    private readonly FileMenu _file;
    private readonly TopBanner _banner;
    private readonly ControlPanel _panel;
    private readonly ViewportOverlays _overlays;
    private readonly PropGizmo _gizmo = new();
    private readonly ModelImportDialog _import;

    public ViewOptions View { get; } = new();

    public EditorUi(IEditorCommands cmd)
    {
        _file = new FileMenu(cmd, s => Status = s);
        _banner = new TopBanner(cmd, _file, View);
        _panel = new ControlPanel(cmd);
        _overlays = new ViewportOverlays(View);
        _import = new ModelImportDialog(s => Status = s);
    }

    /// <summary>The prop gizmo has the mouse: clicks and drags are its, not the 3D view's.</summary>
    public bool GizmoHasMouse => _gizmo.HasMouse;

    /// <summary>The cursor is within the prop gizmo's circle (see <see cref="PropGizmo.Area"/>).</summary>
    /// <summary>Asks whether to save unsaved changes, then runs <paramref name="quit"/> (unless cancelled).</summary>
    public void AskBeforeQuit(EditorDocument doc, Action quit) => _file.AskBeforeQuit(doc, quit);

    public bool OverGizmo(Vector2 mouse) => _gizmo.Area is { } a && Vector2.Distance(mouse, a.Centre) <= a.Radius;

    public string Status
    {
        get => _panel.Status;
        set => _panel.Status = value;
    }

    /// <summary>Screen space covered by the banner (top) and control panel (bottom), for framing the map.</summary>
    public static (float Top, float Bottom) Insets => (TopBanner.BannerTop + TopBanner.BannerHeight, ControlPanel.Height + ControlPanel.Margin);

    public void Draw(ToolContext c, ToolManager tools, ICamera camera, Vector2 window, Matrix4x4 viewProjection)
    {
        _overlays.Draw(c, camera, window, viewProjection);
        if (tools.Active is HandTool { Transforming: false }) _gizmo.Draw(c, camera, window, viewProjection);
        else _gizmo.Hide();
        _banner.Draw(c, tools, window);
        _panel.Draw(c, tools, window);
        _file.RunPendingDialog();
        _import.Draw(c, tools);
    }

    public void PromptOpen(EditorDocument doc) => _file.PromptOpen(doc);
    public void Save(EditorDocument doc) => _file.Save(doc);

    /// <summary>Asks for an OBJ file, then for its scale, and imports it into the map.</summary>
    public void PromptImportModel(EditorDocument doc) => _file.PromptImportModel(doc, _import.Begin);
}
