using NeighbourhoodCreator.Editor.Rendering.Gl;
using Silk.NET.OpenGL;

namespace NeighbourhoodCreator.Editor.Rendering;

/// <summary>
/// Optional full-screen pass over the editor's view: the scene is drawn into an offscreen target, then copied to the
/// window in 15-bit colour with ordered dithering (the game's art is 8-bit and dithered).
/// </summary>
public sealed class PostProcess : IDisposable
{
    private readonly GL _gl;
    private readonly ShaderProgram _shader;
    private readonly uint _vao;
    private RenderTarget? _target;

    public PostProcess(GL gl)
    {
        _gl = gl;
        _shader = ShaderProgram.FromResources(gl, "dither");
        _vao = gl.GenVertexArray();
    }

    /// <summary>Redirects drawing into the offscreen target (sized to the framebuffer).</summary>
    public void Begin(int width, int height)
    {
        if (_target is null || _target.Width != width || _target.Height != height)
        {
            _target?.Dispose();
            _target = new RenderTarget(_gl, width, height);
        }
        _target.Bind();
    }

    /// <summary>Copies the target to the window with the dither; <paramref name="pixel"/> = framebuffer pixels per dither cell.</summary>
    public void End(float pixel)
    {
        _target!.Unbind();
        _gl.Viewport(0, 0, (uint)_target.Width, (uint)_target.Height);
        _gl.Disable(EnableCap.DepthTest);
        _shader.Use();
        _gl.ActiveTexture(TextureUnit.Texture0);
        _gl.BindTexture(TextureTarget.Texture2D, _target.ColorTexture);
        _shader.Set("uScene", 0);
        _shader.Set("uPixel", MathF.Max(1, pixel));
        _gl.BindVertexArray(_vao);
        _gl.DrawArrays(PrimitiveType.Triangles, 0, 3);
        _gl.BindVertexArray(0);
    }

    public void Dispose()
    {
        _target?.Dispose();
        _shader.Dispose();
        _gl.DeleteVertexArray(_vao);
    }
}
