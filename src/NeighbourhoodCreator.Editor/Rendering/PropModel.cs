using NeighbourhoodCreator.Editor.Rendering.Gl;
using Silk.NET.OpenGL;

namespace NeighbourhoodCreator.Editor.Rendering;

/// <summary>
/// A map prop's GPU model: one instanced mesh per material, textured or vertex-coloured (an embedded .ncpm prop is a
/// single coloured part). Drawn with the decoration shader; textures come from the shared <see cref="TextureCache"/>.
/// </summary>
public sealed class PropModel : IDisposable
{
    public const int TextureUnit = 6;
    private readonly GL _gl;
    private readonly List<(GpuMesh Mesh, uint Texture)> _parts = [];

    /// <summary>All parts' vertices together (for bounds and pictures).</summary>
    public float[] Vertices { get; }

    public PropModel(GL gl, IReadOnlyList<ModelPart> parts, Func<float[], GpuMesh> newMesh, TextureCache textures)
    {
        _gl = gl;
        foreach (var p in parts) _parts.Add((newMesh(p.Vertices), p.Texture is null ? 0u : textures.Get(p.Texture)));
        Vertices = [.. parts.SelectMany(p => p.Vertices)];
    }

    public void SetInstances(float[] data)
    {
        foreach (var (mesh, _) in _parts) mesh.SetInstances(data);
    }

    public void Draw(ShaderProgram shader)
    {
        shader.Set("uTex", TextureUnit);
        foreach (var (mesh, tex) in _parts)
        {
            shader.Set("uTextured", tex != 0 ? 1f : 0f);
            if (tex != 0)
            {
                _gl.ActiveTexture(Silk.NET.OpenGL.TextureUnit.Texture0 + TextureUnit);
                _gl.BindTexture(TextureTarget.Texture2D, tex);
                _gl.ActiveTexture(Silk.NET.OpenGL.TextureUnit.Texture0);
            }
            mesh.Draw();
        }
        shader.Set("uTextured", 0f);
    }

    public void Dispose()
    {
        foreach (var (mesh, _) in _parts) mesh.Dispose();
    }
}

/// <summary>Prop textures (the OBJ props' PNG/JPG files, the built-in props' embedded pictures, the images embedded
/// with imported models, keyed by their content), loaded once per key (mipmapped, repeating).</summary>
public sealed class TextureCache : IDisposable
{
    private readonly GL _gl;
    private readonly Dictionary<string, uint> _byKey = new();

    public TextureCache(GL gl) => _gl = gl;

    public unsafe uint Get(ModelTexture texture)
    {
        if (_byKey.TryGetValue(texture.Key, out uint t)) return t;
        StbImageSharp.ImageResult image;
        using (var s = texture.Open()) image = StbImageSharp.ImageResult.FromStream(s, StbImageSharp.ColorComponents.RedGreenBlueAlpha);
        t = _gl.GenTexture();
        _gl.BindTexture(TextureTarget.Texture2D, t);
        fixed (byte* p = image.Data)
            _gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.Rgba8, (uint)image.Width, (uint)image.Height, 0,
                PixelFormat.Rgba, PixelType.UnsignedByte, p);
        _gl.GenerateMipmap(TextureTarget.Texture2D);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)GLEnum.LinearMipmapLinear);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)GLEnum.Linear);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)GLEnum.Repeat);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)GLEnum.Repeat);
        return _byKey[texture.Key] = t;
    }

    public void Dispose()
    {
        foreach (var t in _byKey.Values) _gl.DeleteTexture(t);
    }
}
