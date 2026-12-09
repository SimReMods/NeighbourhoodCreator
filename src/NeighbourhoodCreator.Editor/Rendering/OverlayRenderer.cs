using System.Numerics;
using NeighbourhoodCreator.Editor.Rendering.Gl;
using NeighbourhoodCreator.Core.Geometry;
using NeighbourhoodCreator.Core.Model;
using Silk.NET.OpenGL;

namespace NeighbourhoodCreator.Editor.Rendering;

/// <summary>Immediate-mode translucent shapes draped over the terrain (lot footprints, previews). Cleared every frame.</summary>
public sealed class OverlayRenderer : IDisposable
{
    private readonly GL _gl;
    private readonly ShaderProgram _shader;
    private readonly GpuMesh _tris, _lines, _xray;
    private readonly List<float> _triData = [], _lineData = [], _xrayData = [];
    private const float Lift = 0.35f;

    public OverlayRenderer(GL gl)
    {
        _gl = gl;
        _shader = ShaderProgram.FromResources(gl, "overlay");
        _tris = new GpuMesh(gl, 7, new VertexAttribute(0, 3, 0), new VertexAttribute(1, 4, 3));
        _lines = new GpuMesh(gl, 7, new VertexAttribute(0, 3, 0), new VertexAttribute(1, 4, 3)) { Primitive = PrimitiveType.Lines };
        _xray = new GpuMesh(gl, 7, new VertexAttribute(0, 3, 0), new VertexAttribute(1, 4, 3)) { Primitive = PrimitiveType.Lines };
    }

    private static float H(Neighbourhood nb, float x, float z) =>
        MathF.Max(nb.Terrain.Sample(x, z), nb.Settings.WaterLevel) + Lift;

    /// <summary>Filled rectangle that follows the terrain.</summary>
    public void FillRect(Neighbourhood nb, RectI r, Vector4 color, float step = 2)
    {
        int nx = Math.Max(1, (int)MathF.Ceiling(r.Width / step)), nz = Math.Max(1, (int)MathF.Ceiling(r.Height / step));
        for (int j = 0; j < nz; j++)
        for (int i = 0; i < nx; i++)
        {
            float x0 = r.X + r.Width * i / (float)nx, x1 = r.X + r.Width * (i + 1) / (float)nx;
            float z0 = r.Y + r.Height * j / (float)nz, z1 = r.Y + r.Height * (j + 1) / (float)nz;
            Tri(nb, x0, z0, x0, z1, x1, z0, color);
            Tri(nb, x1, z0, x0, z1, x1, z1, color);
        }
    }

    private void Tri(Neighbourhood nb, float ax, float az, float bx, float bz, float cx, float cz, Vector4 c)
    {
        foreach (var (x, z) in new[] { (ax, az), (bx, bz), (cx, cz) })
            _triData.AddRange([x, H(nb, x, z), z, c.X, c.Y, c.Z, c.W]);
    }

    /// <summary>Outline of a rectangle that follows the terrain.</summary>
    public void OutlineRect(Neighbourhood nb, RectI r, Vector4 color, float step = 2)
    {
        Polyline(nb, [new(r.X, r.Y), new(r.Right, r.Y), new(r.Right, r.Bottom), new(r.X, r.Bottom), new(r.X, r.Y)], color, step);
    }

    public void Polyline(Neighbourhood nb, IReadOnlyList<Vector2> pts, Vector4 color, float step = 2)
    {
        for (int k = 0; k + 1 < pts.Count; k++)
        {
            var a = pts[k];
            var b = pts[k + 1];
            int n = Math.Max(1, (int)MathF.Ceiling(Vector2.Distance(a, b) / step));
            for (int s = 0; s < n; s++)
            {
                var p = Vector2.Lerp(a, b, s / (float)n);
                var q = Vector2.Lerp(a, b, (s + 1) / (float)n);
                _lineData.AddRange([p.X, H(nb, p.X, p.Y) + 0.05f, p.Y, color.X, color.Y, color.Z, color.W]);
                _lineData.AddRange([q.X, H(nb, q.X, q.Y) + 0.05f, q.Y, color.X, color.Y, color.Z, color.W]);
            }
        }
    }

    /// <summary>
    /// Outline of a box standing at <paramref name="centre"/> (its base), <paramref name="halfX"/> x
    /// <paramref name="halfZ"/> tiles, from <paramref name="bottom"/> to <paramref name="top"/> above the base, turned
    /// (and tilted) about the base by <paramref name="orientation"/>. Drawn on top of everything, so it shows through
    /// the object it frames.
    /// </summary>
    public void Box(Vector3 centre, float halfX, float halfZ, float bottom, float top, Matrix4x4 orientation, Vector4 color)
    {
        Vector3 P(float lx, float y, float lz) => centre + Vector3.Transform(new Vector3(lx, y, lz), orientation);
        var corners = new[] { (-halfX, -halfZ), (halfX, -halfZ), (halfX, halfZ), (-halfX, halfZ) };
        for (int k = 0; k < 4; k++)
        {
            var (ax, az) = corners[k];
            var (bx, bz) = corners[(k + 1) % 4];
            XrayLine(P(ax, bottom, az), P(bx, bottom, bz), color);
            XrayLine(P(ax, top, az), P(bx, top, bz), color);
            XrayLine(P(ax, bottom, az), P(ax, top, az), color);
        }
    }

    /// <summary>A straight line in the world, drawn on top of everything (e.g. an axis lock).</summary>
    public void Line(Vector3 a, Vector3 b, Vector4 color) => XrayLine(a, b, color);

    private void XrayLine(Vector3 a, Vector3 b, Vector4 c)
    {
        _xrayData.AddRange([a.X, a.Y, a.Z, c.X, c.Y, c.Z, c.W]);
        _xrayData.AddRange([b.X, b.Y, b.Z, c.X, c.Y, c.Z, c.W]);
    }

    public void Draw(in FrameContext f)
    {
        if (_triData.Count == 0 && _lineData.Count == 0 && _xrayData.Count == 0) return;
        _gl.Enable(EnableCap.Blend);
        _gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        _gl.DepthMask(false);
        _shader.Use();
        _shader.Set("uViewProj", f.ViewProjection);
        _tris.SetVertices(_triData.ToArray(), dynamic: true);
        _tris.Draw();
        _lines.SetVertices(_lineData.ToArray(), dynamic: true);
        _lines.Draw();
        if (_xrayData.Count > 0)
        {
            _gl.Disable(EnableCap.DepthTest);
            _xray.SetVertices(_xrayData.ToArray(), dynamic: true);
            _xray.Draw();
            _gl.Enable(EnableCap.DepthTest);
        }
        _gl.DepthMask(true);
        _gl.Disable(EnableCap.Blend);
        _triData.Clear();
        _lineData.Clear();
        _xrayData.Clear();
    }

    public void Discard()
    {
        _triData.Clear();
        _lineData.Clear();
        _xrayData.Clear();
    }

    public void Dispose()
    {
        _tris.Dispose();
        _lines.Dispose();
        _xray.Dispose();
        _shader.Dispose();
    }
}
