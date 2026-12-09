using System.Numerics;
using System.Reflection;
using Silk.NET.OpenGL;

namespace NeighbourhoodCreator.Editor.Rendering.Gl;

/// <summary>A linked GLSL program with cached uniform locations.</summary>
public sealed class ShaderProgram : IDisposable
{
    private readonly GL _gl;
    private readonly Dictionary<string, int> _uniforms = new();
    public uint Handle { get; }

    public ShaderProgram(GL gl, string vertexSource, string fragmentSource)
    {
        _gl = gl;
        uint vs = Compile(ShaderType.VertexShader, vertexSource);
        uint fs = Compile(ShaderType.FragmentShader, fragmentSource);
        Handle = gl.CreateProgram();
        gl.AttachShader(Handle, vs);
        gl.AttachShader(Handle, fs);
        gl.LinkProgram(Handle);
        gl.GetProgram(Handle, ProgramPropertyARB.LinkStatus, out int ok);
        if (ok == 0) throw new InvalidOperationException("Shader link failed: " + gl.GetProgramInfoLog(Handle));
        gl.DetachShader(Handle, vs);
        gl.DetachShader(Handle, fs);
        gl.DeleteShader(vs);
        gl.DeleteShader(fs);
    }

    /// <summary>Loads <c>name.vert</c> / <c>name.frag</c> from the embedded Shaders folder.</summary>
    public static ShaderProgram FromResources(GL gl, string name) =>
        new(gl, LoadResource(name + ".vert"), LoadResource(name + ".frag"));

    private static string LoadResource(string file)
    {
        var asm = Assembly.GetExecutingAssembly();
        string? res = asm.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith(".Shaders." + file, StringComparison.Ordinal));
        if (res is null) throw new FileNotFoundException($"Embedded shader '{file}' not found.");
        using var s = asm.GetManifestResourceStream(res)!;
        using var r = new StreamReader(s);
        return r.ReadToEnd();
    }

    private uint Compile(ShaderType type, string src)
    {
        uint s = _gl.CreateShader(type);
        _gl.ShaderSource(s, src);
        _gl.CompileShader(s);
        _gl.GetShader(s, ShaderParameterName.CompileStatus, out int ok);
        if (ok == 0) throw new InvalidOperationException($"{type} compile failed: {_gl.GetShaderInfoLog(s)}");
        return s;
    }

    public void Use() => _gl.UseProgram(Handle);

    private int Loc(string name)
    {
        if (!_uniforms.TryGetValue(name, out int loc))
        {
            loc = _gl.GetUniformLocation(Handle, name);
            _uniforms[name] = loc;
        }
        return loc;
    }

    public void Set(string name, int v) => _gl.Uniform1(Loc(name), v);
    public void Set(string name, float v) => _gl.Uniform1(Loc(name), v);
    public void Set(string name, Vector2 v) => _gl.Uniform2(Loc(name), v.X, v.Y);
    public void Set(string name, Vector3 v) => _gl.Uniform3(Loc(name), v.X, v.Y, v.Z);
    public void Set(string name, Vector4 v) => _gl.Uniform4(Loc(name), v.X, v.Y, v.Z, v.W);
    public void Set(string name, ReadOnlySpan<float> v) => _gl.Uniform1(Loc(name), (uint)v.Length, v);

    public unsafe void Set(string name, Matrix4x4 m) => _gl.UniformMatrix4(Loc(name), 1, false, (float*)&m);

    public void Dispose() => _gl.DeleteProgram(Handle);
}
