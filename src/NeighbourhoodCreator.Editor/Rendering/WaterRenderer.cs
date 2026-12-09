using System.Numerics;
using NeighbourhoodCreator.Editor.Rendering.Gl;
using NeighbourhoodCreator.Core.Model;
using Silk.NET.OpenGL;

namespace NeighbourhoodCreator.Editor.Rendering;

/// <summary>One animated plane at the water level, clipped to where the terrain is below it.</summary>
public sealed class WaterRenderer : IDisposable
{
    /// <summary>Glints one map pixel each (bakes, as on the game's map) instead of a few screen pixels (the view).</summary>
    public bool MapPixelDetail { get; set; }

    private readonly GL _gl;
    private readonly ShaderProgram _shader;
    private readonly GpuMesh _mesh;
    private float _builtSize = -1, _builtLevel = float.NaN;
    // Flow map (WaterFlow): rebuilt when the terrain or water level changes, at most every FlowRefresh seconds while
    // sculpting (it walks the whole map).
    private const float FlowRefresh = 0.5f;
    private Texture2D? _flow;
    private Neighbourhood? _flowOf;
    private int _flowTerrain = -1;
    private float _flowLevel = float.NaN, _flowBuiltAt = -10;

    public Vector3 Deep { get; set; } = new(0.12f, 0.22f, 0.42f);   // the game map's river (30, 54, 102)
    public Vector3 Shallow { get; set; } = new(0.21f, 0.30f, 0.50f);

    public WaterRenderer(GL gl)
    {
        _gl = gl;
        _shader = ShaderProgram.FromResources(gl, "water");
        _mesh = new GpuMesh(gl, 3, new VertexAttribute(0, 3, 0));
    }

    public void Draw(in FrameContext f, Neighbourhood nb, SharedTextures tex, Texture2D heights)
    {
        float s = nb.WorldSize, y = nb.Settings.WaterLevel;
        if (s != _builtSize || y != _builtLevel)
        {
            _mesh.SetVertices([0, y, 0, s, y, 0, s, y, s, 0, y, 0, s, y, s, 0, y, s]);
            _builtSize = s;
            _builtLevel = y;
        }
        UpdateFlow(nb, f.Time);
        _gl.Enable(EnableCap.Blend);
        _gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        _gl.DepthMask(false);
        _shader.Use();
        _shader.Set("uViewProj", f.ViewProjection);
        f.ApplyShadow(_shader);
        _shader.Set("uTime", f.Time);
        _shader.Set("uMapPixelDetail", MapPixelDetail ? 1f : 0f);
        _shader.Set("uPxScale", (float)nb.Settings.TileHalfWidthPx / 2f);
        _shader.Set("uHeightUv", new Vector2(1f / nb.Terrain.Spacing, nb.Terrain.VertexCount));
        _shader.Set("uWaterLevel", y);
        var (deep, shallow) = nb.Settings.WaterColour is { Length: 3 } w
            ? (new Vector3(w[0], w[1], w[2]) / 255f * 0.92f, new Vector3(w[0], w[1], w[2]) / 255f * 1.3f)
            : (Deep, Shallow);
        _shader.Set("uDeep", deep);
        _shader.Set("uShallow", shallow);
        tex.WaterNoise.Bind(0);
        _shader.Set("uNoise", 0);
        heights.Bind(1);
        _shader.Set("uHeight", 1);
        _flow!.Bind(2);
        _shader.Set("uFlow", 2);
        _mesh.Draw();
        _gl.DepthMask(true);
        _gl.Disable(EnableCap.Blend);
    }

    private void UpdateFlow(Neighbourhood nb, float time)
    {
        int n = nb.Terrain.VertexCount;
        bool stale = !ReferenceEquals(nb, _flowOf) || nb.Terrain.Version != _flowTerrain || nb.Settings.WaterLevel != _flowLevel;
        if (_flow is not null && (!stale || (ReferenceEquals(nb, _flowOf) && time - _flowBuiltAt < FlowRefresh))) return;
        if (_flow is null || _flow.Width != n)
        {
            _flow?.Dispose();
            _flow = new Texture2D(_gl, n, n, InternalFormat.Rgba8, PixelFormat.Rgba, PixelType.UnsignedByte);
        }
        var flow = WaterFlow.Compute(nb.Terrain, nb.Settings.WaterLevel);
        var rgba = new byte[n * n * 4];
        for (int k = 0; k < flow.Length; k++)
        {
            rgba[k * 4] = (byte)Math.Clamp(flow[k].X * 127.5f + 127.5f, 0, 255);
            rgba[k * 4 + 1] = (byte)Math.Clamp(flow[k].Y * 127.5f + 127.5f, 0, 255);
            rgba[k * 4 + 3] = 255;
        }
        _flow.Upload<byte>(rgba);
        (_flowOf, _flowTerrain, _flowLevel, _flowBuiltAt) = (nb, nb.Terrain.Version, nb.Settings.WaterLevel, time);
    }

    public void Dispose()
    {
        _flow?.Dispose();
        _mesh.Dispose();
        _shader.Dispose();
    }
}
