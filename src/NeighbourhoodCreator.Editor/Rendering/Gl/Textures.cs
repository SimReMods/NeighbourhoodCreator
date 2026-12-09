using Silk.NET.OpenGL;

namespace NeighbourhoodCreator.Editor.Rendering.Gl;

public sealed class Texture2D : IDisposable
{
    private readonly GL _gl;
    public uint Handle { get; }
    public int Width { get; private set; }
    public int Height { get; private set; }
    private readonly InternalFormat _internal;
    private readonly PixelFormat _format;
    private readonly PixelType _type;

    public Texture2D(GL gl, int width, int height, InternalFormat internalFormat, PixelFormat format, PixelType type,
        bool repeat = false, bool mipmaps = false)
    {
        _gl = gl;
        _internal = internalFormat;
        _format = format;
        _type = type;
        Handle = gl.GenTexture();
        Width = width;
        Height = height;
        gl.BindTexture(TextureTarget.Texture2D, Handle);
        var wrap = repeat ? GLEnum.Repeat : GLEnum.ClampToEdge;
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)wrap);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)wrap);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)(mipmaps ? GLEnum.LinearMipmapLinear : GLEnum.Linear));
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)GLEnum.Linear);
        Mipmaps = mipmaps;
    }

    public bool Mipmaps { get; }

    public unsafe void Upload<T>(ReadOnlySpan<T> data) where T : unmanaged
    {
        _gl.BindTexture(TextureTarget.Texture2D, Handle);
        _gl.PixelStore(PixelStoreParameter.UnpackAlignment, 1);
        fixed (T* p = data)
            _gl.TexImage2D(TextureTarget.Texture2D, 0, _internal, (uint)Width, (uint)Height, 0, _format, _type, p);
        if (Mipmaps) _gl.GenerateMipmap(TextureTarget.Texture2D);
    }

    /// <summary>Replaces rows <paramref name="y0"/>.. of the texture (<paramref name="data"/>: whole rows).</summary>
    public unsafe void UploadRows<T>(int y0, int rows, ReadOnlySpan<T> data) where T : unmanaged
    {
        _gl.BindTexture(TextureTarget.Texture2D, Handle);
        _gl.PixelStore(PixelStoreParameter.UnpackAlignment, 1);
        fixed (T* p = data)
            _gl.TexSubImage2D(TextureTarget.Texture2D, 0, 0, y0, (uint)Width, (uint)rows, _format, _type, p);
        if (Mipmaps) _gl.GenerateMipmap(TextureTarget.Texture2D);
    }

    public void Bind(int unit)
    {
        _gl.ActiveTexture(TextureUnit.Texture0 + unit);
        _gl.BindTexture(TextureTarget.Texture2D, Handle);
    }

    public void Dispose() => _gl.DeleteTexture(Handle);
}

/// <summary>RGBA8 2D texture array with mipmaps (terrain materials).</summary>
public sealed class TextureArray : IDisposable
{
    private readonly GL _gl;
    public uint Handle { get; }

    public unsafe TextureArray(GL gl, int size, IReadOnlyList<byte[]> layersRgba)
    {
        _gl = gl;
        Handle = gl.GenTexture();
        gl.BindTexture(TextureTarget.Texture2DArray, Handle);
        gl.PixelStore(PixelStoreParameter.UnpackAlignment, 1);
        gl.TexImage3D(TextureTarget.Texture2DArray, 0, InternalFormat.Rgba8, (uint)size, (uint)size, (uint)layersRgba.Count, 0,
            PixelFormat.Rgba, PixelType.UnsignedByte, null);
        for (int l = 0; l < layersRgba.Count; l++)
            fixed (byte* p = layersRgba[l])
                gl.TexSubImage3D(TextureTarget.Texture2DArray, 0, 0, 0, l, (uint)size, (uint)size, 1, PixelFormat.Rgba, PixelType.UnsignedByte, p);
        gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureWrapS, (int)GLEnum.Repeat);
        gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureWrapT, (int)GLEnum.Repeat);
        gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureMinFilter, (int)GLEnum.LinearMipmapLinear);
        gl.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureMagFilter, (int)GLEnum.Linear);
        gl.GenerateMipmap(TextureTarget.Texture2DArray);
    }

    public void Bind(int unit)
    {
        _gl.ActiveTexture(TextureUnit.Texture0 + unit);
        _gl.BindTexture(TextureTarget.Texture2DArray, Handle);
    }

    public void Dispose() => _gl.DeleteTexture(Handle);
}
