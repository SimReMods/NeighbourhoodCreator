using NeighbourhoodCreator.Editor.Rendering.Gl;
using NeighbourhoodCreator.Core.Model;
using Silk.NET.OpenGL;

namespace NeighbourhoodCreator.Editor.Rendering;

/// <summary>
/// Builds road geometry from road cells: draped on the terrain, lifted into bridges over water.
/// Kerbs/sidewalks are drawn in the shader from the neighbour mask so junctions and corners come out right.
/// </summary>
public sealed class RoadRenderer : IDisposable
{
    private const int Subdiv = 6;
    private const float Lift = 0.15f;
    private const float BridgeClearance = 1.4f;

    private readonly GL _gl;
    private readonly ShaderProgram _shader;
    // Every road, then (for styles with a snow look) the roads near snow again in that look, faded in by how much snow
    // lies around each vertex: the road turns snowy gradually as it climbs into the snow.
    private readonly GpuMesh _mesh, _snowMesh;
    private int _roadVersion = -1, _terrainVersion = -1, _materialVersion = -1;
    private Neighbourhood? _bound;

    public RoadRenderer(GL gl)
    {
        _gl = gl;
        _shader = ShaderProgram.FromResources(gl, "road");
        _mesh = new GpuMesh(gl, 8, new VertexAttribute(0, 3, 0), new VertexAttribute(1, 2, 3),
            new VertexAttribute(2, 1, 5), new VertexAttribute(3, 1, 6), new VertexAttribute(4, 1, 7));
        _snowMesh = new GpuMesh(gl, 8, new VertexAttribute(0, 3, 0), new VertexAttribute(1, 2, 3),
            new VertexAttribute(2, 1, 5), new VertexAttribute(3, 1, 6), new VertexAttribute(4, 1, 7));
    }

    /// <summary>Height of the road surface at a world point (bridge deck over water).</summary>
    public static float SurfaceHeight(Neighbourhood nb, float x, float z) =>
        MathF.Max(nb.Terrain.Sample(x, z) + Lift, nb.Settings.WaterLevel + BridgeClearance);

    private void Sync(Neighbourhood nb)
    {
        if (ReferenceEquals(nb, _bound) && nb.Roads.Version == _roadVersion && nb.Terrain.Version == _terrainVersion
            && nb.Materials.Version == _materialVersion) return;
        _bound = nb;
        _roadVersion = nb.Roads.Version;
        _terrainVersion = nb.Terrain.Version;
        _materialVersion = nb.Materials.Version;

        var plain = new List<float>();
        var snowy = new List<float>();
        var roads = nb.Roads;
        bool snowLook = RoadLook.SnowFor(nb.Settings.RoadStyle) is not null;
        foreach (var (cx, cy) in roads.Cells())
        {
            var v = plain;
            int mask = (int)roads.Links(cx, cy);
            if (roads.IsRoad(cx - 1, cy - 1)) mask |= 16;
            if (roads.IsRoad(cx + 1, cy - 1)) mask |= 32;
            if (roads.IsRoad(cx - 1, cy + 1)) mask |= 64;
            if (roads.IsRoad(cx + 1, cy + 1)) mask |= 128;
            var r = roads.CellRect(cx, cy);
            float step = r.Width / (float)Subdiv;
            for (int j = 0; j < Subdiv; j++)
            for (int i = 0; i < Subdiv; i++)
            {
                float u0 = i / (float)Subdiv, u1 = (i + 1) / (float)Subdiv, w0 = j / (float)Subdiv, w1 = (j + 1) / (float)Subdiv;
                void P(List<float> to, float u, float w, float snow)
                {
                    float x = r.X + u * r.Width, z = r.Y + w * r.Height;
                    to.AddRange([x, SurfaceHeight(nb, x, z), z, u, w, mask, 1f, snow]);
                }
                P(v, u0, w0, 1); P(v, u0, w1, 1); P(v, u1, w0, 1);
                P(v, u1, w0, 1); P(v, u0, w1, 1); P(v, u1, w1, 1);
                if (!snowLook) continue;
                float Snow(float u, float w) => SnowAt(nb, r.X + u * r.Width, r.Y + w * r.Height);
                float s00 = Snow(u0, w0), s01 = Snow(u0, w1), s10 = Snow(u1, w0), s11 = Snow(u1, w1);
                if (s00 + s01 + s10 + s11 <= 0) continue;
                P(snowy, u0, w0, s00); P(snowy, u0, w1, s01); P(snowy, u1, w0, s10);
                P(snowy, u1, w0, s10); P(snowy, u0, w1, s01); P(snowy, u1, w1, s11);
            }
            AddBridgeSides(nb, v, r, (RoadLinks)(mask & 15), step);
        }
        _mesh.SetVertices(plain.ToArray());
        _snowMesh.SetVertices(snowy.ToArray());
    }

    /// <summary>How snowy the road is at (x, z), 0..1: the snow painted around it (a few tiles each way, so the
    /// change is gradual along the road).</summary>
    private static float SnowAt(Neighbourhood nb, float x, float z)
    {
        var m = nb.Materials;
        float sum = 0;
        int count = 0;
        for (int k = -2; k <= 2; k++)
        for (int l = -2; l <= 2; l++)
        {
            int i = (int)((x + k * 2) / m.Spacing), j = (int)((z + l * 2) / m.Spacing);
            if (i < 0 || j < 0 || i >= m.Resolution || j >= m.Resolution) continue;
            sum += m.Get(i, j, TerrainMaterial.SnowGrass) / 255f;
            count++;
        }
        float t = Math.Clamp((sum / Math.Max(count, 1) - 0.15f) / 0.5f, 0, 1);
        return t * t * (3 - 2 * t);
    }

    /// <summary>Concrete fascia and parapets along open edges of a cell where the deck is above the ground.</summary>
    private static void AddBridgeSides(Neighbourhood nb, List<float> v, Core.Geometry.RectI r, RoadLinks links, float step)
    {
        void Edge(float x0, float z0, float x1, float z1)
        {
            int n = (int)MathF.Ceiling(MathF.Max(MathF.Abs(x1 - x0), MathF.Abs(z1 - z0)) / step);
            for (int k = 0; k < n; k++)
            {
                float ta = k / (float)n, tb = (k + 1) / (float)n;
                float ax = x0 + (x1 - x0) * ta, az = z0 + (z1 - z0) * ta, bx = x0 + (x1 - x0) * tb, bz = z0 + (z1 - z0) * tb;
                float ha = SurfaceHeight(nb, ax, az), hb = SurfaceHeight(nb, bx, bz);
                float ga = nb.Terrain.Sample(ax, az), gb = nb.Terrain.Sample(bx, bz);
                if (ha - ga < 0.6f && hb - gb < 0.6f) continue;
                Quad(v, ax, az, bx, bz, ha - 0.8f, hb - 0.8f, ha, hb, 0.75f);       // fascia
                Quad(v, ax, az, bx, bz, ha, hb, ha + 0.6f, hb + 0.6f, 1.0f);        // parapet
            }
        }
        if (!links.HasFlag(RoadLinks.MinY)) Edge(r.X, r.Y, r.Right, r.Y);
        if (!links.HasFlag(RoadLinks.MaxY)) Edge(r.X, r.Bottom, r.Right, r.Bottom);
        if (!links.HasFlag(RoadLinks.MinX)) Edge(r.X, r.Y, r.X, r.Bottom);
        if (!links.HasFlag(RoadLinks.MaxX)) Edge(r.Right, r.Y, r.Right, r.Bottom);
    }

    private static void Quad(List<float> v, float ax, float az, float bx, float bz, float a0, float b0, float a1, float b1, float shade)
    {
        void P(float x, float y, float z) => v.AddRange([x, y, z, 0, 0, -1, shade, 1]);
        P(ax, a0, az); P(bx, b0, bz); P(ax, a1, az);
        P(ax, a1, az); P(bx, b0, bz); P(bx, b1, bz);
    }

    public void Draw(in FrameContext f, Neighbourhood nb, SharedTextures tex)
    {
        Sync(nb);
        _shader.Use();
        _shader.Set("uViewProj", f.ViewProjection);
        f.ApplyShadow(_shader);
        _shader.Set("uSidewalk", 1f / roadsCell(nb));
        _shader.Set("uCurb", 0.6f / roadsCell(nb));
        _shader.Set("uNarrow", nb.Settings.RoadStyle == RoadStyle.Narrow ? 3.2f / roadsCell(nb) : 0f);
        var look = RoadLook.For(nb.Settings.RoadStyle);
        _shader.Set("uClassic", look is null ? 0f : 1f);
        _shader.Set("uCellSize", (float)roadsCell(nb));
        _shader.Set("uPxScale", (float)nb.Settings.TileHalfWidthPx / 2f);
        if (look is not null) SetLook(look);
        tex.Macro.Bind(0);
        _shader.Set("uMacro", 0);
        // Classic roads fade their edges through coverage (smooth with multisampling, crisp in bakes).
        _gl.Enable(EnableCap.SampleAlphaToCoverage);
        _mesh.Draw();
        _gl.Disable(EnableCap.SampleAlphaToCoverage);
        if (RoadLook.SnowFor(nb.Settings.RoadStyle) is { } snowLook)
        {
            // Over the plain road, blended by each vertex's snow amount.
            SetLook(snowLook);
            _gl.Enable(EnableCap.Blend);
            _gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
            _snowMesh.Draw();
            _gl.Disable(EnableCap.Blend);
        }
    }

    private static float roadsCell(Neighbourhood nb) => nb.Roads.CellSize;

    private void SetLook(RoadLook l)
    {
        _shader.Set("uHalfWidth", l.HalfWidth);
        _shader.Set("uAsphalt", l.Asphalt);
        _shader.Set("uGrain", l.Grain);
        _shader.Set("uKerb", l.Kerb);
        _shader.Set("uKerbOuter", l.KerbOuter);
        _shader.Set("uKerbInner", l.KerbInner);
        _shader.Set("uEdgeInset", l.EdgeLineInset);
        _shader.Set("uEdgeWidth", l.EdgeLineWidth);
        _shader.Set("uEdgeLine", l.EdgeLine);
        _shader.Set("uCentreWidth", l.CentreWidth);
        _shader.Set("uCentre", l.Centre);
        _shader.Set("uCentreDash", l.CentreDash);
        _shader.Set("uCentreGap", l.CentreGap);
        _shader.Set("uSoftness", l.Softness);
        _shader.Set("uRail", l.Rail ? 1f : 0f);
        _shader.Set("uKerbsThrough", l.KerbsThroughJunctions ? 1f : 0f);
    }

    public void Dispose()
    {
        _mesh.Dispose();
        _snowMesh.Dispose();
        _shader.Dispose();
    }
}
