using System.Numerics;
using Hexa.NET.ImGui;
using Hexa.NET.ImGuizmo;
using Silk.NET.Input;
using Silk.NET.OpenGL;
using Silk.NET.Windowing;

namespace NeighbourhoodCreator.Editor.UI.ImGuiBackend;

/// <summary>
/// Owns the Dear ImGui context for a Silk.NET window: feeds it input, display size and time each frame, and renders
/// its output with OpenGL. Call <see cref="Update"/> before building the UI and <see cref="Render"/> after.
/// </summary>
public sealed class ImGuiController : IDisposable
{
    private readonly IView _view;
    private readonly ImGuiContextPtr _context;
    private readonly ImGuiRenderer _renderer;
    private readonly ImGuiInput _input;

    /// <param name="addFonts">Adds the fonts to the atlas (glyphs are rasterised on demand at the framebuffer scale).</param>
    public ImGuiController(GL gl, IView view, IInputContext input, Action addFonts)
    {
        _view = view;
        _context = ImGui.CreateContext();
        ImGui.SetCurrentContext(_context);
        // ImGuizmo lives in its own native library with its own context pointer.
        ImGuizmo.SetImGuiContext(_context);
        _renderer = new ImGuiRenderer(gl);
        addFonts();
        _input = new ImGuiInput(input);
    }

    /// <summary>Starts a UI frame.</summary>
    public void Update(float deltaTime)
    {
        var io = ImGui.GetIO();
        var size = new Vector2(_view.Size.X, _view.Size.Y);
        io.DisplaySize = size;
        if (size.X > 0 && size.Y > 0)
            io.DisplayFramebufferScale = new Vector2(_view.FramebufferSize.X / size.X, _view.FramebufferSize.Y / size.Y);
        io.DeltaTime = deltaTime > 0 ? deltaTime : 1 / 60f;
        ImGui.NewFrame();
        // ImGuizmo's transparent full-screen window, opened first so the gizmo draws behind the editor's panels.
        ImGuizmo.BeginFrame();
    }

    /// <summary>Ends the frame and draws it over whatever is in the framebuffer.</summary>
    public void Render()
    {
        ImGui.Render();
        _renderer.Render(ImGui.GetDrawData());
    }

    public void Dispose()
    {
        _input.Dispose();
        _renderer.Dispose();
        ImGui.DestroyContext(_context);
    }
}
