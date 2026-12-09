using NeighbourhoodCreator.Editor.Rendering.Gl;
using Silk.NET.OpenGL;

namespace NeighbourhoodCreator.Editor.Rendering;

/// <summary>Procedural textures used by several renderers.</summary>
public sealed class SharedTextures : IDisposable
{
    public TextureArray Materials { get; }
    public Texture2D Macro { get; }
    public Texture2D WaterNoise { get; }
    /// <summary>The lot-ground swatch palette and blade texture.</summary>
    public GroundTextures Ground { get; }

    public SharedTextures(GL gl)
    {
        Materials = new TextureArray(gl, ProceduralTextures.MaterialSize, ProceduralTextures.MaterialLayers());
        Macro = new Texture2D(gl, 256, 256, InternalFormat.Rgba8, PixelFormat.Rgba, PixelType.UnsignedByte, repeat: true, mipmaps: true);
        Macro.Upload<byte>(ProceduralTextures.NoiseRg(256, 4, 16, 77));
        WaterNoise = new Texture2D(gl, 256, 256, InternalFormat.Rgba8, PixelFormat.Rgba, PixelType.UnsignedByte, repeat: true, mipmaps: true);
        WaterNoise.Upload<byte>(ProceduralTextures.NoiseRg(256, 8, 12, 91));
        Ground = new GroundTextures(gl);
    }

    public void Dispose()
    {
        Materials.Dispose();
        Macro.Dispose();
        WaterNoise.Dispose();
        Ground.Dispose();
    }
}
