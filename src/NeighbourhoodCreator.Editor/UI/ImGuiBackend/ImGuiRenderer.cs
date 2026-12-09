using System.Numerics;
using Hexa.NET.ImGui;
using NeighbourhoodCreator.Editor.Rendering.Gl;
using Silk.NET.OpenGL;

namespace NeighbourhoodCreator.Editor.UI.ImGuiBackend;

/// <summary>
/// Draws Dear ImGui's draw data with OpenGL 4.1 core and keeps ImGui's own textures (the font atlas, which grows as
/// glyphs are first used) in GL textures. ImGui texture ids are GL texture names, so any GL texture can be shown with
/// <see cref="ImGuiTextures.Of"/>. The GL state the scene relies on is restored after each frame.
/// </summary>
internal sealed unsafe class ImGuiRenderer : IDisposable
{
    private readonly GL _gl;
    private readonly ShaderProgram _shader;
    private readonly uint _vao, _vbo, _ebo;

    public ImGuiRenderer(GL gl)
    {
        _gl = gl;
        _shader = ShaderProgram.FromResources(gl, "imgui");
        _vao = gl.GenVertexArray();
        _vbo = gl.GenBuffer();
        _ebo = gl.GenBuffer();

        gl.GetInteger(GetPName.VertexArrayBinding, out int lastVao);
        gl.GetInteger(GetPName.ArrayBufferBinding, out int lastVbo);
        gl.BindVertexArray(_vao);
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, _vbo);
        gl.BindBuffer(BufferTargetARB.ElementArrayBuffer, _ebo);
        uint stride = (uint)sizeof(ImDrawVert);
        gl.EnableVertexAttribArray(0);
        gl.VertexAttribPointer(0, 2, VertexAttribPointerType.Float, false, stride, (void*)0);
        gl.EnableVertexAttribArray(1);
        gl.VertexAttribPointer(1, 2, VertexAttribPointerType.Float, false, stride, (void*)8);
        gl.EnableVertexAttribArray(2);
        gl.VertexAttribPointer(2, 4, VertexAttribPointerType.UnsignedByte, true, stride, (void*)16);
        gl.BindVertexArray((uint)lastVao);
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, (uint)lastVbo);

        ImGui.GetIO().BackendFlags |= ImGuiBackendFlags.RendererHasVtxOffset | ImGuiBackendFlags.RendererHasTextures;
        gl.GetInteger(GetPName.MaxTextureSize, out int maxTexture);
        var platform = ImGui.GetPlatformIO();
        platform.RendererTextureMaxWidth = maxTexture;
        platform.RendererTextureMaxHeight = maxTexture;
    }

    public void Render(ImDrawDataPtr data)
    {
        int fbWidth = (int)(data.DisplaySize.X * data.FramebufferScale.X);
        int fbHeight = (int)(data.DisplaySize.Y * data.FramebufferScale.Y);
        if (fbWidth <= 0 || fbHeight <= 0) return;

        var saved = GlState.Capture(_gl);
        if (data.Handle->Textures != null)
        {
            var textures = *data.Handle->Textures;
            for (int i = 0; i < textures.Size; i++)
                if (textures.Data[i].Status != ImTextureStatus.Ok) UpdateTexture(textures.Data[i]);
        }
        SetupState(data, fbWidth, fbHeight);

        var clipOffset = data.DisplayPos;
        var clipScale = data.FramebufferScale;
        for (int n = 0; n < data.CmdListsCount; n++)
        {
            var list = data.CmdLists.Data[n];
            _gl.BufferData(BufferTargetARB.ArrayBuffer, (nuint)(list.VtxBuffer.Size * sizeof(ImDrawVert)), list.VtxBuffer.Data, BufferUsageARB.StreamDraw);
            _gl.BufferData(BufferTargetARB.ElementArrayBuffer, (nuint)(list.IdxBuffer.Size * sizeof(ushort)), list.IdxBuffer.Data, BufferUsageARB.StreamDraw);
            for (int i = 0; i < list.CmdBuffer.Size; i++)
            {
                var cmd = new ImDrawCmdPtr(list.CmdBuffer.Data + i);
                // Clip rectangles are in display points; the scissor box is in framebuffer pixels with y up.
                var min = new Vector2((cmd.ClipRect.X - clipOffset.X) * clipScale.X, (cmd.ClipRect.Y - clipOffset.Y) * clipScale.Y);
                var max = new Vector2((cmd.ClipRect.Z - clipOffset.X) * clipScale.X, (cmd.ClipRect.W - clipOffset.Y) * clipScale.Y);
                if (max.X <= min.X || max.Y <= min.Y) continue;
                _gl.Scissor((int)min.X, (int)(fbHeight - max.Y), (uint)(max.X - min.X), (uint)(max.Y - min.Y));
                _gl.BindTexture(TextureTarget.Texture2D, (uint)(ulong)cmd.GetTexID());
                _gl.DrawElementsBaseVertex(PrimitiveType.Triangles, cmd.ElemCount, DrawElementsType.UnsignedShort,
                    (void*)(cmd.IdxOffset * sizeof(ushort)), (int)cmd.VtxOffset);
            }
        }
        saved.Restore(_gl);
    }

    private void SetupState(ImDrawDataPtr data, int fbWidth, int fbHeight)
    {
        _gl.Enable(EnableCap.Blend);
        _gl.BlendEquation(BlendEquationModeEXT.FuncAdd);
        _gl.BlendFuncSeparate(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha, BlendingFactor.One, BlendingFactor.OneMinusSrcAlpha);
        _gl.Disable(EnableCap.CullFace);
        _gl.Disable(EnableCap.DepthTest);
        _gl.Disable(EnableCap.StencilTest);
        _gl.Enable(EnableCap.ScissorTest);
        _gl.PolygonMode(TriangleFace.FrontAndBack, PolygonMode.Fill);
        _gl.Viewport(0, 0, (uint)fbWidth, (uint)fbHeight);

        var pos = data.DisplayPos;
        var size = data.DisplaySize;
        _shader.Use();
        _shader.Set("uProjection", Matrix4x4.CreateOrthographicOffCenter(pos.X, pos.X + size.X, pos.Y + size.Y, pos.Y, -1, 1));
        _shader.Set("uTexture", 0);
        _gl.ActiveTexture(TextureUnit.Texture0);
        _gl.BindVertexArray(_vao);
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, _vbo);
    }

    /// <summary>Creates, updates or frees the GL texture behind one of ImGui's textures, as ImGui asks.</summary>
    private void UpdateTexture(ImTextureDataPtr tex)
    {
        switch (tex.Status)
        {
            case ImTextureStatus.WantCreate:
            {
                uint name = _gl.GenTexture();
                _gl.BindTexture(TextureTarget.Texture2D, name);
                _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
                _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
                _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
                _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
                _gl.PixelStore(PixelStoreParameter.UnpackRowLength, 0);
                _gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.Rgba, (uint)tex.Width, (uint)tex.Height, 0,
                    PixelFormat.Rgba, PixelType.UnsignedByte, tex.GetPixels());
                tex.SetTexID(name);
                tex.SetStatus(ImTextureStatus.Ok);
                break;
            }
            case ImTextureStatus.WantUpdates:
            {
                var r = tex.UpdateRect;
                _gl.BindTexture(TextureTarget.Texture2D, (uint)(ulong)tex.TexID);
                _gl.PixelStore(PixelStoreParameter.UnpackRowLength, tex.Width);
                _gl.TexSubImage2D(TextureTarget.Texture2D, 0, r.X, r.Y, r.W, r.H, PixelFormat.Rgba, PixelType.UnsignedByte, tex.GetPixelsAt(r.X, r.Y));
                _gl.PixelStore(PixelStoreParameter.UnpackRowLength, 0);
                tex.SetStatus(ImTextureStatus.Ok);
                break;
            }
            case ImTextureStatus.WantDestroy when tex.UnusedFrames > 0:
                DestroyTexture(tex);
                break;
        }
    }

    private void DestroyTexture(ImTextureDataPtr tex)
    {
        _gl.DeleteTexture((uint)(ulong)tex.TexID);
        tex.SetTexID(ImTextureID.Null);
        tex.SetStatus(ImTextureStatus.Destroyed);
    }

    public void Dispose()
    {
        var textures = ImGui.GetPlatformIO().Textures;
        for (int i = 0; i < textures.Size; i++)
            if (textures.Data[i].RefCount == 1 && textures.Data[i].Status != ImTextureStatus.Destroyed) DestroyTexture(textures.Data[i]);
        _gl.DeleteBuffer(_vbo);
        _gl.DeleteBuffer(_ebo);
        _gl.DeleteVertexArray(_vao);
        _shader.Dispose();
    }

    /// <summary>The GL state ImGui's drawing changes, captured before and put back after.</summary>
    private struct GlState
    {
        private int _program, _texture, _activeTexture, _arrayBuffer, _vertexArray;
        private int _blendSrcRgb, _blendDstRgb, _blendSrcAlpha, _blendDstAlpha, _blendEquationRgb, _blendEquationAlpha;
        private fixed int _viewport[4];
        private fixed int _scissor[4];
        private fixed int _polygonMode[2];
        private bool _blend, _cullFace, _depthTest, _stencilTest, _scissorTest;

        public static GlState Capture(GL gl)
        {
            var s = new GlState();
            gl.GetInteger(GetPName.ActiveTexture, out s._activeTexture);
            gl.ActiveTexture(TextureUnit.Texture0);
            gl.GetInteger(GetPName.CurrentProgram, out s._program);
            gl.GetInteger(GetPName.TextureBinding2D, out s._texture);
            gl.GetInteger(GetPName.ArrayBufferBinding, out s._arrayBuffer);
            gl.GetInteger(GetPName.VertexArrayBinding, out s._vertexArray);
            gl.GetInteger(GetPName.BlendSrcRgb, out s._blendSrcRgb);
            gl.GetInteger(GetPName.BlendDstRgb, out s._blendDstRgb);
            gl.GetInteger(GetPName.BlendSrcAlpha, out s._blendSrcAlpha);
            gl.GetInteger(GetPName.BlendDstAlpha, out s._blendDstAlpha);
            gl.GetInteger(GetPName.BlendEquationRgb, out s._blendEquationRgb);
            gl.GetInteger(GetPName.BlendEquationAlpha, out s._blendEquationAlpha);
            gl.GetInteger(GetPName.Viewport, s._viewport);
            gl.GetInteger(GetPName.ScissorBox, s._scissor);
            gl.GetInteger(GetPName.PolygonMode, s._polygonMode);
            s._blend = gl.IsEnabled(EnableCap.Blend);
            s._cullFace = gl.IsEnabled(EnableCap.CullFace);
            s._depthTest = gl.IsEnabled(EnableCap.DepthTest);
            s._stencilTest = gl.IsEnabled(EnableCap.StencilTest);
            s._scissorTest = gl.IsEnabled(EnableCap.ScissorTest);
            return s;
        }

        public void Restore(GL gl)
        {
            gl.UseProgram((uint)_program);
            gl.BindTexture(TextureTarget.Texture2D, (uint)_texture);
            gl.ActiveTexture((TextureUnit)_activeTexture);
            gl.BindVertexArray((uint)_vertexArray);
            gl.BindBuffer(BufferTargetARB.ArrayBuffer, (uint)_arrayBuffer);
            gl.BlendEquationSeparate((BlendEquationModeEXT)_blendEquationRgb, (BlendEquationModeEXT)_blendEquationAlpha);
            gl.BlendFuncSeparate((BlendingFactor)_blendSrcRgb, (BlendingFactor)_blendDstRgb, (BlendingFactor)_blendSrcAlpha, (BlendingFactor)_blendDstAlpha);
            Toggle(gl, EnableCap.Blend, _blend);
            Toggle(gl, EnableCap.CullFace, _cullFace);
            Toggle(gl, EnableCap.DepthTest, _depthTest);
            Toggle(gl, EnableCap.StencilTest, _stencilTest);
            Toggle(gl, EnableCap.ScissorTest, _scissorTest);
            gl.PolygonMode(TriangleFace.FrontAndBack, (PolygonMode)_polygonMode[0]);
            gl.Viewport(_viewport[0], _viewport[1], (uint)_viewport[2], (uint)_viewport[3]);
            gl.Scissor(_scissor[0], _scissor[1], (uint)_scissor[2], (uint)_scissor[3]);
        }

        private static void Toggle(GL gl, EnableCap cap, bool on)
        {
            if (on) gl.Enable(cap);
            else gl.Disable(cap);
        }
    }
}
