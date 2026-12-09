using System.Numerics;
using Silk.NET.OpenGL;

namespace NeighbourhoodCreator.Editor.Rendering.Gl;

/// <summary>
/// Depth from the sun: trees and props are drawn into it each frame, and the ground, roads and water darken where
/// something stands between them and the sun (the game's map art has soft shadows under its trees and buildings).
/// </summary>
public sealed class ShadowMap : IDisposable
{
    public const int Unit = 5;          // texture unit the receiving shaders read it from
    private readonly GL _gl;
    private readonly uint _fbo, _depth;
    public int Size { get; }
    public Matrix4x4 ViewProjection { get; private set; }

    public unsafe ShadowMap(GL gl, int size = 4096)
    {
        _gl = gl;
        Size = size;
        _depth = gl.GenTexture();
        gl.BindTexture(TextureTarget.Texture2D, _depth);
        gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.DepthComponent24, (uint)size, (uint)size, 0,
            PixelFormat.DepthComponent, PixelType.UnsignedInt, null);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)GLEnum.Linear);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)GLEnum.Linear);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)GLEnum.ClampToBorder);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)GLEnum.ClampToBorder);
        float* white = stackalloc float[] { 1, 1, 1, 1 };
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureBorderColor, white);
        // Hardware depth comparison: sampling returns how lit the point is, filtered over neighbouring texels.
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureCompareMode, (int)GLEnum.CompareRefToTexture);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureCompareFunc, (int)GLEnum.Lequal);
        _fbo = gl.GenFramebuffer();
        gl.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo);
        gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment, TextureTarget.Texture2D, _depth, 0);
        gl.DrawBuffer(DrawBufferMode.None);
        gl.ReadBuffer(ReadBufferMode.None);
        var status = gl.CheckFramebufferStatus(FramebufferTarget.Framebuffer);
        gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
        if (status != GLEnum.FramebufferComplete) throw new InvalidOperationException($"Shadow framebuffer incomplete: {status}");
    }

    /// <summary>Orthographic view from the sun covering the box (world space).</summary>
    public void Fit(Vector3 sunDirection, Vector3 min, Vector3 max)
    {
        var centre = (min + max) / 2;
        var dir = Vector3.Normalize(sunDirection);
        var up = MathF.Abs(dir.Y) > 0.99f ? Vector3.UnitZ : Vector3.UnitY;
        var view = Matrix4x4.CreateLookAt(centre + dir * 1000, centre, up);
        float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
        for (int i = 0; i < 8; i++)
        {
            var c = new Vector3((i & 1) == 0 ? min.X : max.X, (i & 2) == 0 ? min.Y : max.Y, (i & 4) == 0 ? min.Z : max.Z);
            var p = Vector3.Transform(c, view);
            x0 = MathF.Min(x0, p.X); x1 = MathF.Max(x1, p.X);
            y0 = MathF.Min(y0, p.Y); y1 = MathF.Max(y1, p.Y);
            z0 = MathF.Min(z0, p.Z); z1 = MathF.Max(z1, p.Z);
        }
        ViewProjection = view * Matrix4x4.CreateOrthographicOffCenter(x0, x1, y0, y1, -z1 - 1, -z0 + 1);
    }

    /// <summary>Starts drawing casters; returns the state to restore with <see cref="End"/>.</summary>
    public (int Fbo, int[] Viewport) Begin()
    {
        var viewport = new int[4];
        _gl.GetInteger(GetPName.Viewport, viewport);
        _gl.GetInteger(GetPName.DrawFramebufferBinding, out int fbo);
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo);
        _gl.Viewport(0, 0, (uint)Size, (uint)Size);
        _gl.Clear(ClearBufferMask.DepthBufferBit);
        _gl.Enable(EnableCap.DepthTest);
        // Push casters back a little so surfaces don't shadow themselves.
        _gl.Enable(EnableCap.PolygonOffsetFill);
        _gl.PolygonOffset(2f, 4f);
        return (fbo, viewport);
    }

    public void End((int Fbo, int[] Viewport) saved)
    {
        _gl.Disable(EnableCap.PolygonOffsetFill);
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, (uint)saved.Fbo);
        _gl.Viewport(saved.Viewport[0], saved.Viewport[1], (uint)saved.Viewport[2], (uint)saved.Viewport[3]);
    }

    /// <summary>Binds the depth texture and its matrix for a receiving shader.</summary>
    public void Apply(ShaderProgram p, float strength)
    {
        _gl.ActiveTexture(TextureUnit.Texture0 + Unit);
        _gl.BindTexture(TextureTarget.Texture2D, _depth);
        p.Set("uShadowMap", Unit);
        p.Set("uShadowVP", ViewProjection);
        p.Set("uShadowTexel", 1f / Size);
        p.Set("uShadowStrength", strength);
        _gl.ActiveTexture(TextureUnit.Texture0);
    }

    public void Dispose()
    {
        _gl.DeleteFramebuffer(_fbo);
        _gl.DeleteTexture(_depth);
    }
}
