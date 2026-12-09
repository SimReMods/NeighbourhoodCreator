using Silk.NET.OpenGL;

namespace NeighbourhoodCreator.Editor.Rendering.Gl;

/// <summary>Offscreen framebuffer (RGBA8 colour + 24-bit depth) used for baking and screenshots.</summary>
public sealed class RenderTarget : IDisposable
{
    private readonly GL _gl;
    private readonly uint _fbo, _color, _depth;
    public int Width { get; }
    public uint ColorTexture => _color;
    public int Height { get; }

    public unsafe RenderTarget(GL gl, int width, int height)
    {
        _gl = gl;
        Width = width;
        Height = height;
        _fbo = gl.GenFramebuffer();
        gl.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo);
        _color = gl.GenTexture();
        gl.BindTexture(TextureTarget.Texture2D, _color);
        gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.Rgba8, (uint)width, (uint)height, 0, PixelFormat.Rgba, PixelType.UnsignedByte, null);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)GLEnum.Linear);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)GLEnum.Linear);
        gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, TextureTarget.Texture2D, _color, 0);
        _depth = gl.GenRenderbuffer();
        gl.BindRenderbuffer(RenderbufferTarget.Renderbuffer, _depth);
        gl.RenderbufferStorage(RenderbufferTarget.Renderbuffer, InternalFormat.DepthComponent24, (uint)width, (uint)height);
        gl.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment, RenderbufferTarget.Renderbuffer, _depth);
        var status = gl.CheckFramebufferStatus(FramebufferTarget.Framebuffer);
        gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
        if (status != GLEnum.FramebufferComplete) throw new InvalidOperationException($"Framebuffer incomplete: {status}");
    }

    public void Bind()
    {
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo);
        _gl.Viewport(0, 0, (uint)Width, (uint)Height);
    }

    public void Unbind() => _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);

    /// <summary>Reads the colour buffer as top-down RGB24.</summary>
    public byte[] ReadRgb()
    {
        Bind();
        var rgba = Framebuffers.ReadRgba(_gl, Width, Height);
        Unbind();
        return Framebuffers.FlipToRgb(rgba, Width, Height);
    }

    public void Dispose()
    {
        _gl.DeleteFramebuffer(_fbo);
        _gl.DeleteTexture(_color);
        _gl.DeleteRenderbuffer(_depth);
    }
}

public static class Framebuffers
{
    public static unsafe byte[] ReadRgba(GL gl, int width, int height)
    {
        var data = new byte[width * height * 4];
        gl.PixelStore(PixelStoreParameter.PackAlignment, 1);
        fixed (byte* p = data) gl.ReadPixels(0, 0, (uint)width, (uint)height, PixelFormat.Rgba, PixelType.UnsignedByte, p);
        return data;
    }

    /// <summary>GL rows are bottom-up; returns top-down RGB24.</summary>
    public static byte[] FlipToRgb(byte[] rgba, int width, int height)
    {
        var rgb = new byte[width * height * 3];
        for (int y = 0; y < height; y++)
        {
            int src = (height - 1 - y) * width * 4, dst = y * width * 3;
            for (int x = 0; x < width; x++)
            {
                rgb[dst + x * 3] = rgba[src + x * 4];
                rgb[dst + x * 3 + 1] = rgba[src + x * 4 + 1];
                rgb[dst + x * 3 + 2] = rgba[src + x * 4 + 2];
            }
        }
        return rgb;
    }
}
