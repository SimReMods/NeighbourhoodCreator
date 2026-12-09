using System.Numerics;
using Hexa.NET.ImGui;
using NeighbourhoodCreator.Editor.Baking;
using NeighbourhoodCreator.Editor.Cameras;
using NeighbourhoodCreator.Editor.Editor;
using NeighbourhoodCreator.Editor.Rendering;
using NeighbourhoodCreator.Editor.Rendering.Gl;
using NeighbourhoodCreator.Editor.Tools;
using NeighbourhoodCreator.Editor.UI;
using NeighbourhoodCreator.Editor.UI.ImGuiBackend;
using NeighbourhoodCreator.Editor.UI.Theme;
using NeighbourhoodCreator.Core.Editing;
using NeighbourhoodCreator.Core.Export;
using NeighbourhoodCreator.Core.Generation;
using NeighbourhoodCreator.Core.Lots;
using NeighbourhoodCreator.Core.Model;
using Silk.NET.Input;
using Silk.NET.Maths;
using Silk.NET.OpenGL;
using Silk.NET.Windowing;

namespace NeighbourhoodCreator.Editor;

/// <summary>Window, GL context, input routing and the frame loop. Editing logic lives in tools; drawing in renderers.</summary>
public sealed class EditorApp : IEditorCommands, IDisposable
{
    private readonly StartupOptions _options;
    private readonly IWindow _window;
    private GL _gl = null!;
    private IInputContext _input = null!;
    private ImGuiController _imgui = null!;
    private SceneRenderer _scene = null!;
    private MapBaker _baker = null!;
    private EditorUi _ui = null!;
    private ToolManager _tools = null!;
    private ToolContext _ctx = null!;
    private EditorDocument _doc = null!;
    private readonly LotPlacer _placer = new(new GameLotMapLayout());
    private readonly MapCamera _mapCamera = new();
    private PostProcess? _post;
    private Splash? _splash;
    // Closing the window with unsaved changes asks first: the request is held here until the next frame shows the box.
    private bool _quitRequested, _quitConfirmed;
    private Silk.NET.GLFW.GlfwCallbacks.WindowCloseCallback? _onCloseRequest;
    private bool _thumbnailsWarm;
    private readonly FreeCamera _freeCamera = new();
    private ICamera _camera;

    private Vector2 _mouse, _lastMouse;
    private bool _leftDown, _rightDown, _middleDown, _toolStroke;
    private float _time;
    private int _frame;
    private string? _pendingScreenshot;
    private bool _framedOnce;

    public int ExitCode { get; private set; }

    public EditorApp(StartupOptions options)
    {
        _options = options;
        _camera = options.Camera is "free" or "orbit" ? _freeCamera : _mapCamera;
        var wo = WindowOptions.Default with
        {
            Title = "Neighbourhood Creator by SimRe",
            Size = new Vector2D<int>((int)options.WindowSize.X, (int)options.WindowSize.Y),
            API = new GraphicsAPI(ContextAPI.OpenGL, ContextProfile.Core, ContextFlags.ForwardCompatible, new APIVersion(4, 1)),
            VSync = true,
            PreferredDepthBufferBits = 24,
            Samples = 4, // smooth edges; plant pictures use alpha to coverage
        };
        _window = Window.Create(wo);
        _window.Load += OnLoad;
        _window.Render += OnRender;
        _window.FramebufferResize += s => _gl?.Viewport(s);
        _window.Closing += OnClosing;
    }

    public void Run() => _window.Run();

    private Vector2 WindowSize => new(_window.Size.X, _window.Size.Y);

    private void OnLoad()
    {
        _gl = GL.GetApi(_window);
        SetWindowIcon();
        HookCloseRequest();
        _input = _window.CreateInput();
        _imgui = new ImGuiController(_gl, _window, _input, SimsFonts.Load);
        SimsStyle.Apply();
        // The splash goes up before the rest loads (not for runs that only render a picture and quit).
        if (!_options.Exit && _options.ScreenshotPath is null && _options.BakePath is null)
        {
            _splash = new Splash(_gl);
            _gl.Viewport(_window.FramebufferSize);
            _imgui.Update(1 / 60f);
            _splash.Draw(0, WindowSize);
            _gl.ClearColor(0.02f, 0.02f, 0.18f, 1);
            _gl.Clear(ClearBufferMask.ColorBufferBit);
            _imgui.Render();
            _window.SwapBuffers();
        }
        _scene = new SceneRenderer(_gl);
        _baker = new MapBaker(_gl, _scene);
        _tools = new ToolManager();
        _ui = new EditorUi(this);

        var nb = _options.OpenPath is not null ? Core.Persistence.NeighbourhoodSerializer.Load(_options.OpenPath)
            : _options.Demo ? DemoNeighbourhood.Build() : Neighbourhood.CreateFlat();
        _doc = new EditorDocument(nb);
        if (_options.OpenPath is not null) _doc.Replace(nb, _options.OpenPath);
        _doc.Replaced += () => _ctx.Selection.LotId = null;
        _ctx = new ToolContext
        {
            Document = _doc,
            Scene = _scene,
            LotPlacer = _placer,
            Selection = new EditorSelection(),
            LotStatus = new LotStatusCache(_placer),
            PromptImportModel = () => _ui.PromptImportModel(_doc),
        };
        if (_options.GamePreview) _ui.View.GamePreview = true;
        if (_options.Tool?.Split(':') is [var toolName, .. var page] &&
            _tools.Tools.FirstOrDefault(t => t.Name.StartsWith(toolName, StringComparison.OrdinalIgnoreCase)) is { } tool)
        {
            _tools.Activate(tool, _ctx);
            if (page is ["props"] && _tools.Tools.OfType<PropsTool>().FirstOrDefault() is { } props) _tools.Activate(props, _ctx);
            else if (page is [var palette] && tool is DecorationTool deco) deco.ShowPalette(palette);
        }
        if (_options.SelectHouseId is { } hid) _ctx.Selection.LotId = nb.Lots.FirstOrDefault(l => l.HouseId == hid)?.Id;

        foreach (var m in _input.Mice)
        {
            m.MouseDown += OnMouseDown;
            m.MouseUp += OnMouseUp;
            m.MouseMove += (_, p) => _mouse = p;
            m.Scroll += OnScroll;
        }
        foreach (var k in _input.Keyboards) k.KeyDown += OnKeyDown;
        _gl.Viewport(_window.FramebufferSize);
    }

    /// <summary>
    /// Holds back the window's close (its close button, Cmd+Q) while the map has unsaved changes, to ask first.
    /// </summary>
    private unsafe void HookCloseRequest()
    {
        if (_window.Native?.Glfw is not { } handle) return;
        var glfw = Silk.NET.GLFW.GlfwProvider.GLFW.Value;
        // The window library's own close handling still runs for every close that is let through.
        Silk.NET.GLFW.GlfwCallbacks.WindowCloseCallback? previous = null;
        _onCloseRequest = w =>
        {
            if (_quitConfirmed || _options.IsBatch || _doc is not { IsDirty: true })
            {
                previous?.Invoke(w);
                return;
            }
            glfw.SetWindowShouldClose(w, false);
            _quitRequested = true;
        };
        previous = glfw.SetWindowCloseCallback((Silk.NET.GLFW.WindowHandle*)handle, _onCloseRequest);
    }

    /// <summary>The window's title-bar and taskbar icon (Windows and Linux; macOS takes it from the app bundle).</summary>
    private void SetWindowIcon()
    {
        using var stream = typeof(EditorApp).Assembly.GetManifestResourceStream("icon.png");
        if (stream is null) return;
        var image = StbImageSharp.ImageResult.FromStream(stream, StbImageSharp.ColorComponents.RedGreenBlueAlpha);
        var icon = new Silk.NET.Core.RawImage(image.Width, image.Height, image.Data);
        _window.SetWindowIcon(ref icon);
    }

    // ---------------------------------------------------------------- input

    // A left press held back for one frame while a prop's gizmo shows (see OnMouseDown).
    private bool _pressPending;

    // Cmd/Ctrl+C on a selected prop keeps it here; Cmd/Ctrl+V places a copy (same prop, scale, rotation, height).
    private Decoration? _copiedProp;

    private void CopyProp()
    {
        int i = _ctx.Selection.PropIndex(_doc.Neighbourhood);
        if (i < 0) return;
        _copiedProp = _doc.Neighbourhood.Decorations.Items[i];
        _ui.Status = "Prop copied";
    }

    /// <summary>
    /// Places the copied prop under the cursor (or a few tiles from the original when the cursor is off the map), selects
    /// the copy and starts grabbing it (G), so it follows the cursor until a click.
    /// </summary>
    private void PasteProp()
    {
        if (_copiedProp is not { } p) return;
        var nb = _doc.Neighbourhood;
        UpdateContext(0);
        var at = _ctx.Ground ?? new Vector2(p.X + 4, p.Z + 4);
        float max = nb.WorldSize - 0.01f;
        var copy = p with { X = Math.Clamp(at.X, 0, max), Z = Math.Clamp(at.Y, 0, max) };
        _doc.BeginEdit("Paste prop");
        nb.Decorations.Add(copy);
        _ctx.Selection.SelectProp(nb, nb.Decorations.Items.Count - 1);
        var hand = _tools.Tools.OfType<HandTool>().First();
        if (_tools.Active != hand) _tools.Activate(hand, _ctx);
        hand.StartGrab(_ctx, copy, newEdit: false);   // the copy follows the cursor until a click, as after G
    }

    private bool UiWantsMouse => ImGui.GetIO().WantCaptureMouse || _ui.GizmoHasMouse;

    /// <summary>
    /// The wheel belongs to the UI (lists, combos) only over the banner, the bottom panel or an open popup: elsewhere
    /// it zooms, even over the gizmo (whose full-screen ImGui window would otherwise swallow it).
    /// </summary>
    private bool ScrollOverUi
    {
        get
        {
            var (top, bottom) = EditorUi.Insets;
            bool overPanel = _mouse.Y < top || _mouse.Y > WindowSize.Y - bottom;
            return ImGui.GetIO().WantCaptureMouse && (overPanel || ImGui.IsPopupOpen("", ImGuiPopupFlags.AnyPopupId | ImGuiPopupFlags.AnyPopupLevel));
        }
    }

    private void OnMouseDown(IMouse m, MouseButton b)
    {
        if (_splash is { Active: true })
        {
            _splash.Skip();
            return;
        }
        if (UiWantsMouse) return;
        _lastMouse = _mouse;
        switch (b)
        {
            case MouseButton.Left:
                _leftDown = true;
                // With a prop's gizmo showing, the gizmo sees the click first (its hover test can lag a frame behind
                // the click): the tool gets the press after this frame's gizmo pass, unless a handle took it.
                if (_tools.Active is HandTool && _ctx.Selection.PropIndex(_doc.Neighbourhood) >= 0)
                {
                    _pressPending = true;
                    break;
                }
                _toolStroke = true;
                UpdateContext(0);
                _tools.Active.OnPress(_ctx);
                break;
            case MouseButton.Right: _rightDown = true; break;
            case MouseButton.Middle: _middleDown = true; break;
        }
    }

    private void OnMouseUp(IMouse m, MouseButton b)
    {
        switch (b)
        {
            case MouseButton.Left:
                _leftDown = false;
                if (_toolStroke) _tools.Active.OnRelease(_ctx);
                _toolStroke = false;
                break;
            case MouseButton.Right: _rightDown = false; break;
            case MouseButton.Middle: _middleDown = false; break;
        }
    }

    private void OnScroll(IMouse m, ScrollWheel w)
    {
        if (ScrollOverUi) return;
        _camera.Zoom(_doc.Neighbourhood, w.Y, _mouse, WindowSize);
    }

    private void OnKeyDown(IKeyboard k, Key key, int _)
    {
        if (_splash is { Active: true })
        {
            _splash.Skip();
            return;
        }
        if (ImGui.GetIO().WantTextInput) return;
        bool cmd = k.IsKeyPressed(Key.SuperLeft) || k.IsKeyPressed(Key.SuperRight) || k.IsKeyPressed(Key.ControlLeft) || k.IsKeyPressed(Key.ControlRight);
        bool shift = k.IsKeyPressed(Key.ShiftLeft) || k.IsKeyPressed(Key.ShiftRight);
        switch (key)
        {
            case Key.Z when cmd && shift: _doc.Redo(); break;
            case Key.Z when cmd: _doc.Undo(); break;
            case Key.S when cmd: _ui.Save(_doc); break;
            case Key.O when cmd: _ui.PromptOpen(_doc); break;
            case Key.C when cmd && shift: CopyMapImage(); break;
            case Key.C when cmd: CopyProp(); break;
            case Key.V when cmd: PasteProp(); break;
            case Key.C when !cmd: ToggleCamera(); break;
            // 1-8 pick the tools in toolbar order.
            case >= Key.Number1 and <= Key.Number9 when !cmd && key - Key.Number1 < _tools.Tools.Count:
                _tools.Activate(_tools.Tools[key - Key.Number1], _ctx);
                break;
            case Key.F: FrameView(); break;
            // With a prop selected, G grabs it (Select tool) instead of toggling the grid.
            case Key.G when !cmd && !(_tools.Active is HandTool && _ctx.Selection.PropIndex(_doc.Neighbourhood) >= 0):
                _ui.View.ShowGrid = !_ui.View.ShowGrid;
                break;
            // Esc goes back to the Select tool from any other tool.
            case Key.Escape when _tools.Active is not HandTool && !ImGui.GetIO().WantTextInput:
                _tools.Activate(_tools.Tools.OfType<HandTool>().First(), _ctx);
                break;
            case Key.Delete or Key.Backspace when _ctx.Selection.Lot(_doc.Neighbourhood) is { } lot:
                LotInspector.Delete(_ctx, lot);
                break;
            case Key.Delete or Key.Backspace when _ctx.Selection.PropIndex(_doc.Neighbourhood) >= 0:
                PropInspector.Delete(_ctx);
                break;
        }
    }

    private void UpdateContext(float dt)
    {
        var nb = _doc.Neighbourhood;
        var vp = _camera.ViewProjection(nb, WindowSize);
        var cursor = _mouse;
        if (_options.CursorMapPx is { } mp && _camera is MapCamera mc) cursor = mc.MapToScreen(mp, WindowSize);
        bool overUi = UiWantsMouse && !_toolStroke && _options.CursorMapPx is null;
        _ctx.CursorRay = CameraMath.ScreenRay(vp, cursor, WindowSize);
        (_ctx.ViewProjection, _ctx.Cursor, _ctx.Viewport) = (vp, cursor, WindowSize);
        _ctx.Hit = overUi ? null : nb.Terrain.Raycast(_ctx.CursorRay.Value);
        if (_ctx.Hit is { } h && h.Y < nb.Settings.WaterLevel)
        {
            // Snap the cursor to the water surface so tools work on rivers as seen.
            var ray = CameraMath.ScreenRay(vp, cursor, WindowSize);
            float t = (nb.Settings.WaterLevel - ray.Origin.Y) / ray.Direction.Y;
            if (t > 0) _ctx.Hit = ray.At(t) with { Y = h.Y };
        }
        _ctx.DeltaTime = dt;
        var kb = _input.Keyboards.FirstOrDefault();
        _ctx.Shift = kb is not null && (kb.IsKeyPressed(Key.ShiftLeft) || kb.IsKeyPressed(Key.ShiftRight));
        _ctx.Ctrl = kb is not null && (kb.IsKeyPressed(Key.ControlLeft) || kb.IsKeyPressed(Key.SuperLeft));
    }

    // ---------------------------------------------------------------- frame

    private void OnRender(double dtd)
    {
        FrameProfiler.BeginFrame();
        if (FrameProfiler.Enabled && Environment.GetEnvironmentVariable("NC_PROFILE_STROKE") == "1")
        {
            // Simulates a brush stroke: the terrain and materials change every frame.
            _doc.Neighbourhood.Terrain.MarkChanged();
            _doc.Neighbourhood.Materials.MarkChanged();
        }
        float dt = (float)Math.Min(dtd, 0.1);
        _time += dt;
        _frame++;
        _imgui.Update(dt);
        var nb = _doc.Neighbourhood;
        var window = WindowSize;
        if (!_framedOnce)
        {
            (_mapCamera.TopInset, _mapCamera.BottomInset) = EditorUi.Insets;
            _mapCamera.Frame(nb, window);
            _freeCamera.Frame(nb, window);
            if (_options.Look is { } look)
                _freeCamera.LookAt(nb, new Vector3(look.X, nb.Terrain.Sample(look.X, look.Y), look.Y), look.Z);
            _framedOnce = true;
        }

        // camera navigation
        var delta = _mouse - _lastMouse;
        if (_middleDown || (_rightDown && _camera is MapCamera)) _camera.Pan(nb, delta, window);
        else if (_rightDown) _camera.Rotate(delta);
        _lastMouse = _mouse;
        var fly = ReadFlyInput();
        if (_camera is FreeCamera free) free.Fly(nb, fly, dt);
        else if (fly.Move != Vector3.Zero) _camera.Pan(nb, new Vector2(-fly.Move.X, fly.Move.Z) * (fly.Fast ? 1600 : 500) * dt, window);

        UpdateContext(dt);
        using (FrameProfiler.Section("tool drag")) if (_leftDown && _toolStroke) _tools.Active.OnDrag(_ctx);
        using (FrameProfiler.Section("tool update")) _tools.Active.Update(_ctx);
        using (FrameProfiler.Section("lot overlays")) if (_ui.View.ShowLots) LotVisuals.DrawAll(_ctx);

        using (FrameProfiler.Section("game preview")) UpdateGamePreview(nb, dt);
        var vp = _camera.ViewProjection(nb, window);
        _gl.Viewport(_window.FramebufferSize);
        _scene.TerrainOverlay.GridHidden = !_ui.View.ShowGrid;
        _scene.ClearColor = _camera is FreeCamera ? new Vector3(0.62f, 0.75f, 0.9f) : new Vector3(0.02f, 0.02f, 0.18f);
        var scene = new SceneOptions(SimsSign: _ui.View.ShowSimsSign);
        if (_ui.View.Dither15)
        {
            var fb = _window.FramebufferSize;
            _post ??= new PostProcess(_gl);
            _post.Begin(fb.X, fb.Y);
            _scene.Render(nb, vp, _time, scene);
            // One dither cell per map pixel in the map view (at its zoom); per screen pixel in the free camera.
            float retina = window.X > 0 ? fb.X / window.X : 1;
            _post.End(_camera is MapCamera mc ? mc.Scale * retina : retina);
        }
        else _scene.Render(nb, vp, _time, scene);
        // Prop thumbnails rendered ahead of the Props palette: generously behind the splash, a little per frame after.
        if (!_thumbnailsWarm)
            using (FrameProfiler.Section("thumbnail warm-up"))
                _thumbnailsWarm = !_scene.Decorations.WarmUpThumbnails(_splash is { Active: true } ? 40 : 4);
        if (_quitRequested)
        {
            _quitRequested = false;
            _ui.AskBeforeQuit(_doc, () =>
            {
                _quitConfirmed = true;
                _window.Close();
            });
        }
        using (FrameProfiler.Section("ui build")) _ui.Draw(_ctx, _tools, _camera, window, vp);
        if (_pressPending)
        {
            _pressPending = false;
            // A click within the gizmo's circle that no handle took is dropped, not passed to the map (no deselecting).
            if (_leftDown && !_ui.GizmoHasMouse && !_ui.OverGizmo(_mouse))
            {
                _toolStroke = true;
                UpdateContext(0);
                _tools.Active.OnPress(_ctx);
            }
        }
        if (_splash is { Active: true } splash)
        {
            // Timed from the first editor frame, so a slow load still gets the whole hold.
            splash.Draw(dt, window);
            if (!splash.Active) _splash = null;
        }
        using (FrameProfiler.Section("ui render")) _imgui.Render();

        if (_pendingScreenshot is not null)
        {
            CaptureWindow(_pendingScreenshot);
            _pendingScreenshot = null;
            if (_options.IsBatch) _window.Close();
        }
        RunBatchSteps();
    }

    private void CaptureWindow(string path)
    {
        var fb = _window.FramebufferSize;
        _gl.ReadBuffer(ReadBufferMode.Back);
        var rgba = Framebuffers.ReadRgba(_gl, fb.X, fb.Y);
        new RgbImage(fb.X, fb.Y, Framebuffers.FlipToRgb(rgba, fb.X, fb.Y)).Save(path);
        _ui.Status = $"Saved {path}";
        Console.WriteLine($"Screenshot: {path}");
    }

    /// <summary>Command-line actions, run once a few frames in (textures uploaded, UI laid out).</summary>
    private void RunBatchSteps()
    {
        if (_frame != 4) return;
        try
        {
            foreach (var stroke in _options.Strokes) RunStroke(stroke);
            foreach (var model in _options.ImportModels) ImportModel(model);
            foreach (var prop in _options.Props) PlaceProp(prop);
            if (_options.SelectPropId is { } pid)
            {
                int index = _doc.Neighbourhood.Decorations.Items.ToList().FindIndex(d => d.Prop == pid);
                if (index >= 0) _ctx.Selection.SelectProp(_doc.Neighbourhood, index);
            }
            if (_options.SavePath is { } save) Save(save);
            if (_options.BakePath is { } bake) BakeImage(bake);
            if (_options.ExportBackgroundDir is { } bg) ExportBackground(bg);
            if (_options.ScreenshotPath is { } shot) _pendingScreenshot = shot;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(e);
            ExitCode = 1;
            _window.Close();
            return;
        }
        if (_options.IsBatch && _options.ScreenshotPath is null) _window.Close();
    }

    /// <summary>GL objects must go while the context still exists.</summary>
    private void OnClosing()
    {
        _post?.Dispose();
        _scene?.Dispose();
        _imgui?.Dispose();
        _scene = null!;
        _imgui = null!;
    }

    /// <summary>Simulates a mouse stroke "tool:x1,y1:x2,y2[:shift]" in map pixels through the real tool code.</summary>
    private void RunStroke(string spec)
    {
        var parts = spec.Split(':');
        var tool = _tools.Tools.First(t => t.Name.StartsWith(parts[0], StringComparison.OrdinalIgnoreCase));
        _tools.Activate(tool, _ctx);
        Vector2 P(string s) { var v = s.Split(','); return new Vector2(float.Parse(v[0]), float.Parse(v[1])); }
        var a = P(parts[1]);
        var b = P(parts[2]);
        bool shift = parts.Length > 3 && parts[3] == "shift";
        const int steps = 30;
        for (int k = 0; k <= steps; k++)
        {
            var px = Vector2.Lerp(a, b, k / (float)steps);
            var nb = _doc.Neighbourhood;
            var g = DemoNeighbourhood.Footprint(nb, px);
            _ctx.Hit = new Vector3(g.X, nb.Terrain.Sample(g.X, g.Y), g.Y);
            _ctx.DeltaTime = 1 / 30f;
            _ctx.Shift = shift;
            tool.Update(_ctx);
            if (k == 0) tool.OnPress(_ctx);
            else tool.OnDrag(_ctx);
        }
        tool.OnRelease(_ctx);
        _scene.Overlay.Discard();
        Console.WriteLine($"Stroke {spec}: {_doc.Neighbourhood.Lots.Count} lots, {_doc.Neighbourhood.Roads.Cells().Count()} road cells");
    }

    /// <summary>Imports an OBJ model into the map at the command line's scale and up axis.</summary>
    private void ImportModel(string path)
    {
        void Report(string message)
        {
            _ui.Status = message;
            Console.WriteLine(message);
        }
        if (ModelImportDialog.Read(path, Report) is { } files &&
            ModelImportDialog.Import(_doc, files, files.Name, _options.ImportScale, _options.ImportUp, Report) is { } model)
        {
            _tools.Get<PropsTool>().Choose(model.Id);
            Console.WriteLine($"Model {model.Id}: {model.Size.X:0.##} x {model.Size.Z:0.##} tiles, {model.Size.Y:0.##} high");
        }
    }

    /// <summary>Places a map prop from "id:x,y[:degrees[:scale]]" (map pixels), for screenshots and bakes.</summary>
    private void PlaceProp(string spec)
    {
        var parts = spec.Split(':');
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        var xy = parts[1].Split(',');
        var nb = _doc.Neighbourhood;
        var g = DemoNeighbourhood.Footprint(nb, new Vector2(float.Parse(xy[0], inv), float.Parse(xy[1], inv)));
        float rotation = parts.Length > 2 ? float.Parse(parts[2], inv) * MathF.PI / 180 : 0;
        float? scale = parts.Length > 3 ? float.Parse(parts[3], inv) : null;
        bool ok = MapPropPlacer.Place(nb, parts[0], g.X, g.Y, rotation, scale);
        Console.WriteLine(ok ? $"Prop {parts[0]} at tile {g.X:0.0},{g.Y:0.0}" : $"Prop {spec}: unknown id or off the map");
    }

    // ---------------------------------------------------------------- commands

    public void NewFlat(NeighbourhoodRegion region) => _doc.Replace(RegionNeighbourhood.BuildFlat(region), null);
    public void NewDemo() => _doc.Replace(DemoNeighbourhood.Build(), null);

    public void Open(string path) => Try(() => _doc.Open(path), $"Opened {path}");
    public void Save(string? path) => Try(() => _doc.Save(path), $"Saved {path ?? _doc.FilePath}");

    public void BakeImage(string path) => Try(() =>
    {
        _baker.Bake(_doc.Neighbourhood, new BakeOptions()).Save(path);
        _gl.Viewport(_window.FramebufferSize);
    }, $"Baked {path}");

    public void CopyMapImage() => Try(() =>
    {
        string png = Path.Combine(Path.GetTempPath(), "neighbourhood-map.png");
        _baker.Bake(_doc.Neighbourhood, new BakeOptions()).Save(png);
        _gl.Viewport(_window.FramebufferSize);
        ImageClipboard.CopyPng(png);
    }, "Map image copied");

    public void ExportBackground(string directory) => Try(() =>
    {
        _baker.ExportBackground(_doc.Neighbourhood, directory, 6, new BakeOptions());
        _gl.Viewport(_window.FramebufferSize);
    }, $"Exported background to {directory}");

    public bool FreeCameraActive => _camera is FreeCamera;

    /// <summary>Switches between the isometric map view and the free camera, keeping the same spot in view.</summary>
    public void ToggleCamera()
    {
        var nb = _doc.Neighbourhood;
        var window = WindowSize;
        if (_camera is MapCamera)
        {
            var mapPx = _mapCamera.VisibleCenter(window);
            var g = DemoNeighbourhood.Footprint(nb, mapPx);
            var target = new Vector3(g.X, nb.Terrain.Sample(g.X, g.Y), g.Y);
            // Distance at which the perspective view spans the same width of ground as the map view.
            float worldWidth = window.X / _mapCamera.Scale / (float)(nb.Settings.TileHalfWidthPx * Math.Sqrt(2));
            float tanHalf = MathF.Tan(_freeCamera.FieldOfView / 2) * window.X / MathF.Max(1, window.Y);
            _freeCamera.LookAt(nb, target, worldWidth / 2 / tanHalf);
            _camera = _freeCamera;
        }
        else
        {
            var target = _freeCamera.LookTarget(nb) ?? _freeCamera.Position with { Y = nb.Settings.BaseHeight };
            _mapCamera.LookAt(nb.Projection.WorldToMap(target), window);
            _camera = _mapCamera;
        }
    }

    public void FrameView() => _camera.Frame(_doc.Neighbourhood, WindowSize);

    private FlyInput ReadFlyInput()
    {
        var kb = _input.Keyboards.FirstOrDefault();
        if (kb is null || ImGui.GetIO().WantTextInput) return default;
        bool Down(Key k) => kb.IsKeyPressed(k);
        if (Down(Key.SuperLeft) || Down(Key.SuperRight) || Down(Key.ControlLeft) || Down(Key.ControlRight)) return default;
        float Axis(Key pos, Key neg, Key pos2, Key neg2) => (Down(pos) || Down(pos2) ? 1 : 0) - (Down(neg) || Down(neg2) ? 1 : 0);
        var move = new Vector3(Axis(Key.D, Key.A, Key.Right, Key.Left), Axis(Key.E, Key.Q, Key.PageUp, Key.PageDown), Axis(Key.W, Key.S, Key.Up, Key.Down));
        return new FlyInput(move, Down(Key.ShiftLeft) || Down(Key.ShiftRight));
    }
    public void Screenshot(string path) => _pendingScreenshot = path;

    private void Try(Action a, string ok)
    {
        try
        {
            a();
            _ui.Status = ok;
            Console.WriteLine(ok);
        }
        catch (Exception e)
        {
            _ui.Status = "Error: " + e.Message;
            Console.Error.WriteLine(e);
            ExitCode = 1;
        }
    }

    public void Dispose()
    {
        _input?.Dispose();
        _gl?.Dispose();
        _window.Dispose();
    }

    // The game preview (View > Lots as in the game): rebuilt when the map changes, at most a few times a second.
    private (Neighbourhood Nb, int Terrain, int Materials, int Lots)? _previewKey;
    private float _previewWait;
    private readonly GamePreview _gamePreview = new();

    private void UpdateGamePreview(Neighbourhood nb, float dt)
    {
        if (!_ui.View.GamePreview)
        {
            _scene.Terrain.Source = null;
            _previewKey = null;
            return;
        }
        var key = (nb, nb.Terrain.Version, nb.Materials.Version, nb.LotsVersion);
        _previewWait -= dt;
        if (_previewKey == key || (_scene.Terrain.Source is not null && _previewWait > 0)) return;
        _scene.Terrain.Source = _gamePreview.Build(nb);
        _previewKey = key;
        _previewWait = 0.1f;
    }
}
