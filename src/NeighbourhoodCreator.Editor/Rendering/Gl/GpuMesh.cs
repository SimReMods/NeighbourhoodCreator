using Silk.NET.OpenGL;

namespace NeighbourhoodCreator.Editor.Rendering.Gl;

/// <summary>One float vertex attribute: location, component count and offset (in floats) within the vertex.</summary>
public readonly record struct VertexAttribute(uint Location, int Components, int Offset);

/// <summary>VAO + interleaved float VBO + optional uint index buffer, with an optional per-instance buffer.</summary>
public sealed class GpuMesh : IDisposable
{
    private readonly GL _gl;
    private readonly uint _vao, _vbo, _ebo;
    private uint _instanceVbo;
    private readonly int _strideFloats;
    public int VertexCount { get; private set; }
    public int IndexCount { get; private set; }
    public int InstanceCount { get; private set; }
    public PrimitiveType Primitive { get; set; } = PrimitiveType.Triangles;

    public GpuMesh(GL gl, int strideFloats, params VertexAttribute[] attributes)
    {
        _gl = gl;
        _strideFloats = strideFloats;
        _vao = gl.GenVertexArray();
        _vbo = gl.GenBuffer();
        _ebo = gl.GenBuffer();
        gl.BindVertexArray(_vao);
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, _vbo);
        gl.BindBuffer(BufferTargetARB.ElementArrayBuffer, _ebo);
        foreach (var a in attributes) Attrib(a, (uint)(strideFloats * 4));
        gl.BindVertexArray(0);
    }

    private unsafe void Attrib(VertexAttribute a, uint stride)
    {
        _gl.EnableVertexAttribArray(a.Location);
        _gl.VertexAttribPointer(a.Location, a.Components, VertexAttribPointerType.Float, false, stride, (void*)(a.Offset * 4));
    }

    public void SetVertices(ReadOnlySpan<float> data, bool dynamic = false)
    {
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, _vbo);
        _gl.BufferData(BufferTargetARB.ArrayBuffer, data, dynamic ? BufferUsageARB.DynamicDraw : BufferUsageARB.StaticDraw);
        VertexCount = data.Length / _strideFloats;
    }

    public void SetIndices(ReadOnlySpan<uint> data)
    {
        _gl.BindVertexArray(_vao);
        _gl.BindBuffer(BufferTargetARB.ElementArrayBuffer, _ebo);
        _gl.BufferData(BufferTargetARB.ElementArrayBuffer, data, BufferUsageARB.StaticDraw);
        _gl.BindVertexArray(0);
        IndexCount = data.Length;
    }

    /// <summary>Declares a per-instance float buffer (divisor 1).</summary>
    public void DefineInstanceLayout(int strideFloats, params VertexAttribute[] attributes)
    {
        _instanceVbo = _gl.GenBuffer();
        _gl.BindVertexArray(_vao);
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, _instanceVbo);
        foreach (var a in attributes)
        {
            Attrib(a, (uint)(strideFloats * 4));
            _gl.VertexAttribDivisor(a.Location, 1);
        }
        _gl.BindVertexArray(0);
        _instanceStride = strideFloats;
    }

    private int _instanceStride;

    public void SetInstances(ReadOnlySpan<float> data)
    {
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, _instanceVbo);
        _gl.BufferData(BufferTargetARB.ArrayBuffer, data, BufferUsageARB.DynamicDraw);
        InstanceCount = _instanceStride == 0 ? 0 : data.Length / _instanceStride;
    }

    public unsafe void Draw()
    {
        if (VertexCount == 0) return;
        _gl.BindVertexArray(_vao);
        if (_instanceVbo != 0)
        {
            if (InstanceCount == 0) return;
            if (IndexCount > 0) _gl.DrawElementsInstanced(Primitive, (uint)IndexCount, DrawElementsType.UnsignedInt, null, (uint)InstanceCount);
            else _gl.DrawArraysInstanced(Primitive, 0, (uint)VertexCount, (uint)InstanceCount);
        }
        else if (IndexCount > 0) _gl.DrawElements(Primitive, (uint)IndexCount, DrawElementsType.UnsignedInt, null);
        else _gl.DrawArrays(Primitive, 0, (uint)VertexCount);
        _gl.BindVertexArray(0);
    }

    public void Dispose()
    {
        _gl.DeleteVertexArray(_vao);
        _gl.DeleteBuffer(_vbo);
        _gl.DeleteBuffer(_ebo);
        if (_instanceVbo != 0) _gl.DeleteBuffer(_instanceVbo);
    }
}
