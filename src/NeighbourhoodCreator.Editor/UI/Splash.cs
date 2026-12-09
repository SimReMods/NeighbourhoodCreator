using System.Numerics;
using Hexa.NET.ImGui;
using NeighbourhoodCreator.Editor.UI.ImGuiBackend;
using Silk.NET.OpenGL;
using StbImageSharp;

namespace NeighbourhoodCreator.Editor.UI;

/// <summary>
/// The start-up picture: shown while the editor loads, held briefly, then faded out over the editor. A click or a key
/// starts the fade early.
/// </summary>
public sealed class Splash : IDisposable
{
    private const float Hold = 1.6f, Fade = 0.45f;
    private static readonly Vector4 Backdrop = new(0.02f, 0.02f, 0.18f, 1);

    private readonly GL _gl;
    private readonly uint _texture;
    private readonly Vector2 _size;
    private float _shown;

    public bool Active { get; private set; } = true;

    public Splash(GL gl)
    {
        _gl = gl;
        using var stream = typeof(Splash).Assembly.GetManifestResourceStream("splash.png")
                           ?? throw new InvalidOperationException("splash.png resource missing");
        var image = ImageResult.FromStream(stream, ColorComponents.RedGreenBlueAlpha);
        _size = new Vector2(image.Width, image.Height);
        _texture = gl.GenTexture();
        gl.BindTexture(TextureTarget.Texture2D, _texture);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        gl.TexImage2D<byte>(TextureTarget.Texture2D, 0, InternalFormat.Rgba8, (uint)image.Width, (uint)image.Height, 0,
            PixelFormat.Rgba, PixelType.UnsignedByte, image.Data);
        gl.BindTexture(TextureTarget.Texture2D, 0);
    }

    /// <summary>Starts the fade now (once the picture has been up for a moment).</summary>
    public void Skip()
    {
        if (Active && _shown > 0.25f) _shown = MathF.Max(_shown, Hold);
    }

    /// <summary>Draws the splash over everything for this frame (<paramref name="dt"/> = seconds since the last).</summary>
    public void Draw(float dt, Vector2 window)
    {
        if (!Active) return;
        _shown += dt;
        float alpha = _shown <= Hold ? 1 : 1 - (_shown - Hold) / Fade;
        if (alpha <= 0)
        {
            Active = false;
            Dispose();
            return;
        }
        var list = ImGui.GetForegroundDrawList();
        list.AddRectFilled(Vector2.Zero, window, ImGui.ColorConvertFloat4ToU32(Backdrop with { W = alpha }));
        // The picture at its own size, smaller only when the window is.
        float scale = MathF.Min(1, MathF.Min(window.X / _size.X, window.Y / _size.Y));
        var size = _size * scale;
        var min = (window - size) / 2;
        list.AddImage(ImGuiTextures.Of(_texture), min, min + size, Vector2.Zero, Vector2.One,
            ImGui.ColorConvertFloat4ToU32(new Vector4(1, 1, 1, alpha)));
    }

    private bool _disposed;

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _gl.DeleteTexture(_texture);
    }
}
