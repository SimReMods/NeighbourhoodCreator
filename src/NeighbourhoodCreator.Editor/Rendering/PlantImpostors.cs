using System.Numerics;
using NeighbourhoodCreator.Editor.Rendering.Gl;
using NeighbourhoodCreator.Core.Geometry;
using Silk.NET.OpenGL;

namespace NeighbourhoodCreator.Editor.Rendering;

/// <summary>
/// A plant pre-rendered from the map's viewing angle into a mipmapped picture, the way the game draws plants as
/// sprites. Far away a 3D plant is thousands of leaves smaller than a pixel and flickers into dark specks; the
/// picture's mipmaps average them into a soft crown instead.
/// </summary>
public sealed class PlantImpostor : IDisposable
{
    private readonly GL _gl;
    public uint Texture { get; }
    /// <summary>Picture size in tiles along the billboard's right and up axes.</summary>
    public Vector2 Size { get; }
    /// <summary>Where the plant's ground point lies in the picture, in tiles from its bottom-left corner.</summary>
    public Vector2 Anchor { get; }
    /// <summary>Model height in tiles (used to pick model or picture by on-screen size).</summary>
    public float Height { get; }

    private PlantImpostor(GL gl, uint texture, Vector2 size, Vector2 anchor, float height)
    {
        _gl = gl;
        Texture = texture;
        Size = size;
        Anchor = anchor;
        Height = height;
    }

    /// <summary>Billboard axes for the map view; the bake and the draw must agree on them.</summary>
    public static Vector3 Right => MapProjection.ScreenRight;
    public static Vector3 Up => Vector3.Normalize(Vector3.Cross(MapProjection.ScreenRight, MapProjection.ViewDirection));

    private const float PixelsPerTile = 48;
    private const int MaxSide = 256;

    /// <summary>Renders <paramref name="mesh"/> (already uploaded, with a one-instance buffer) with the decoration shader.</summary>
    /// <param name="baked">The model's colours carry its lighting (plants); false lights it in the shader (props).</param>
    public static PlantImpostor Bake(GL gl, ShaderProgram shader, SceneLighting lighting, GpuMesh mesh, float[] vertices, bool baked = true) =>
        Bake(gl, shader, lighting, mesh.Draw, vertices, baked);

    /// <param name="draw">Draws the model (instanced once at the origin) with <paramref name="shader"/> in use.</param>
    public static unsafe PlantImpostor Bake(GL gl, ShaderProgram shader, SceneLighting lighting, Action draw, float[] vertices, bool baked = true)
    {
        // Bounds of the model on the billboard plane.
        float uMin = float.MaxValue, uMax = float.MinValue, vMin = float.MaxValue, vMax = float.MinValue, top = 0;
        for (int i = 0; i < vertices.Length; i += 9)
        {
            var p = new Vector3(vertices[i], vertices[i + 1], vertices[i + 2]);
            float u = Vector3.Dot(p, Right), v = Vector3.Dot(p, Up);
            uMin = MathF.Min(uMin, u); uMax = MathF.Max(uMax, u);
            vMin = MathF.Min(vMin, v); vMax = MathF.Max(vMax, v);
            top = MathF.Max(top, p.Y);
        }
        // A pixel of margin so the mipmaps fade out at the edges instead of clamping.
        float pad = 2 / PixelsPerTile;
        uMin -= pad; uMax += pad; vMin -= pad; vMax += pad;
        var size = new Vector2(uMax - uMin, vMax - vMin);
        float scale = MathF.Min(PixelsPerTile, MaxSide / MathF.Max(size.X, size.Y));
        int w = Math.Max(4, (int)MathF.Ceiling(size.X * scale)), h = Math.Max(4, (int)MathF.Ceiling(size.Y * scale));

        var dir = MapProjection.ViewDirection;
        var view = Matrix4x4.CreateLookAt(-dir * 50, Vector3.Zero, Up);
        var proj = Matrix4x4.CreateOrthographicOffCenter(uMin, uMax, vMin, vMax, 1, 100);

        uint tex = gl.GenTexture();
        gl.BindTexture(TextureTarget.Texture2D, tex);
        gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.Rgba8, (uint)w, (uint)h, 0, PixelFormat.Rgba, PixelType.UnsignedByte, null);
        uint fbo = gl.GenFramebuffer(), depth = gl.GenRenderbuffer();
        gl.BindFramebuffer(FramebufferTarget.Framebuffer, fbo);
        gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, TextureTarget.Texture2D, tex, 0);
        gl.BindRenderbuffer(RenderbufferTarget.Renderbuffer, depth);
        gl.RenderbufferStorage(RenderbufferTarget.Renderbuffer, InternalFormat.DepthComponent24, (uint)w, (uint)h);
        gl.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment, RenderbufferTarget.Renderbuffer, depth);

        Span<int> oldViewport = stackalloc int[4];
        gl.GetInteger(GetPName.Viewport, oldViewport);
        gl.GetInteger(GetPName.DrawFramebufferBinding, out int oldFbo);
        bool depthTest = gl.IsEnabled(EnableCap.DepthTest);
        gl.Viewport(0, 0, (uint)w, (uint)h);
        // Transparent black: covered pixels end up with alpha 1, so the picture is premultiplied and its mipmaps
        // average colour and coverage correctly.
        gl.ClearColor(0, 0, 0, 0);
        gl.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
        gl.Enable(EnableCap.DepthTest);
        shader.Use();
        shader.Set("uViewProj", view * proj);
        lighting.Apply(shader);
        shader.Set("uBaked", baked ? 1f : 0f);
        shader.Set("uLodPixels", 0f);
        draw();

        gl.BindFramebuffer(FramebufferTarget.Framebuffer, (uint)oldFbo);
        gl.Viewport(oldViewport[0], oldViewport[1], (uint)oldViewport[2], (uint)oldViewport[3]);
        if (!depthTest) gl.Disable(EnableCap.DepthTest);
        gl.DeleteFramebuffer(fbo);
        gl.DeleteRenderbuffer(depth);

        gl.BindTexture(TextureTarget.Texture2D, tex);
        gl.GenerateMipmap(TextureTarget.Texture2D);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)GLEnum.LinearMipmapLinear);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)GLEnum.Linear);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)GLEnum.ClampToEdge);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)GLEnum.ClampToEdge);
        return new PlantImpostor(gl, tex, size, new Vector2(-uMin, -vMin), top);
    }

    public void Dispose() => _gl.DeleteTexture(Texture);
}
