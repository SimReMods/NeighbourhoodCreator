using System.Numerics;
using NeighbourhoodCreator.Editor.Rendering.Gl;
using NeighbourhoodCreator.Core.Model;
using Silk.NET.OpenGL;

namespace NeighbourhoodCreator.Editor.Rendering;

/// <summary>Draws the heightfield with splat-blended materials. Re-uploads only when the model version changes.</summary>
public sealed class TerrainRenderer : IDisposable
{
    private readonly GL _gl;
    private readonly ShaderProgram _shader;
    private GpuMesh? _mesh;
    // The material map, sparse: per texel its 4 strongest materials (ids) and their weights, read with texelFetch.
    private Texture2D? _splatIdx, _splatWgt;
    // Swatch colours pre-blended per texel (filtered by the GPU): rgb = flat colour x weight, a = swatch weight; and
    // rgb = blade colour x weight, a = grass-end weight. The shader only loops over materials where map-only ones are.
    private Texture2D? _swatchFlat, _swatchDark;
    private byte[] _sf = [], _sd = [];
    // Outside lots the map is Maxis' painted art, not the game's lot ground: each swatch end in the map's own colour
    // (NeighbourhoodSettings.MaterialColours, measured from the game's picture) pre-blended per texel (rgb x weight),
    // and a mask of the lots' editable areas, where the game's lot look (palette and blades) shows instead.
    private Texture2D? _artFlat, _lotMask;
    private byte[] _af = [];
    private Vector3[] _artColours = [];
    private int _lotMaskVersion = -1;
    private static readonly (Vector3 Flat, Vector3 Dark)[] SwatchEndColours = BuildSwatchEndColours();

    private static (Vector3, Vector3)[] BuildSwatchEndColours()
    {
        var c = new (Vector3, Vector3)[TerrainMaterials.SwatchEnds];
        for (int m = 0; m < c.Length; m++)
        {
            var s = GroundSwatches.Get(TerrainMaterials.Swatch((TerrainMaterial)m));
            int row = TerrainMaterials.IsGrassEnd((TerrainMaterial)m) ? 31 : 0;
            var (r, g, b) = s.Colour(row, GroundSwatch.FlatShade);
            var (r2, g2, b2) = s.Colour(row, GroundSwatch.FlatShade + 60);
            c[m] = (new Vector3(r, g, b), new Vector3(r2, g2, b2));
        }
        return c;
    }

    /// <summary>Blades one map pixel each (bakes) instead of one screen pixel (the editor's view).</summary>
    public bool MapPixelDetail { get; set; }
    private Neighbourhood? _bound;
    private int _heightVersion = -1, _splatVersion = -1;
    private float[] _vertexData = [];
    private byte[] _s0 = [], _s1 = [];

    /// <summary>Terrain heights as an R32F texture (used by the water shader for shorelines).</summary>
    public Texture2D? HeightTexture { get; private set; }

    public TerrainRenderer(GL gl)
    {
        _gl = gl;
        _shader = ShaderProgram.FromResources(gl, "terrain");
    }

    /// <summary>Draw these heights and materials instead of the neighbourhood's (the game preview); same size.</summary>
    public (Heightfield Terrain, SplatMap Materials, byte[] Water)? Source { get; set; }
    // The preview's lot water (per material texel, 255 = water), drawn on the terrain at the lot's own height.
    private Texture2D? _lotWater;
    private byte[]? _lotWaterData;
    private Heightfield? _heightSource;
    private SplatMap? _splatSource;

    public void Sync(Neighbourhood nb)
    {
        if (!ReferenceEquals(nb, _bound)) Rebuild(nb);
        var hf = Source?.Terrain ?? nb.Terrain;
        var sm = Source?.Materials ?? nb.Materials;
        if (!ReferenceEquals(hf, _heightSource) || hf.Version != _heightVersion)
            using (FrameProfiler.Section("  terrain heights up")) { _heightSource = hf; UploadHeights(hf); }
        if (!ReferenceEquals(sm, _splatSource) || sm.Version != _splatVersion)
            using (FrameProfiler.Section("  terrain splat up"))
            {
                // Painting changes a few rows: upload just those (a new source or a full change: everything).
                var dirty = sm.TakeDirty();
                bool same = ReferenceEquals(sm, _splatSource);
                _splatSource = sm;
                UploadSplat(sm, same && dirty is { } d ? (d.J0, d.J1) : (0, sm.Resolution - 1));
            }
        if (nb.LotsVersion != _lotMaskVersion) UploadLotMask(nb);
        var water = Source?.Water;
        if (!ReferenceEquals(water, _lotWaterData))
        {
            _lotWaterData = water;
            int r = sm.Resolution;
            var rgba = new byte[r * r * 4];
            if (water is not null)
                for (int t = 0; t < water.Length && t < r * r; t++) rgba[t * 4] = water[t];
            _lotWater ??= new Texture2D(_gl, r, r, InternalFormat.Rgba8, PixelFormat.Rgba, PixelType.UnsignedByte);
            _lotWater.Upload<byte>(rgba);
        }
    }

    private void Rebuild(Neighbourhood nb)
    {
        _mesh?.Dispose();
        _splatIdx?.Dispose();
        _splatWgt?.Dispose();
        _swatchFlat?.Dispose();
        _swatchDark?.Dispose();
        _artFlat?.Dispose();
        _lotMask?.Dispose();
        _lotWater?.Dispose();
        _lotWater = null;
        _lotWaterData = [];
        HeightTexture?.Dispose();
        _bound = nb;
        var hf = nb.Terrain;
        int n = hf.VertexCount;
        _mesh = new GpuMesh(_gl, 6, new VertexAttribute(0, 3, 0), new VertexAttribute(1, 3, 3));
        var idx = new uint[hf.Cells * hf.Cells * 6];
        int k = 0;
        for (int j = 0; j < hf.Cells; j++)
        for (int i = 0; i < hf.Cells; i++)
        {
            uint a = (uint)(j * n + i), b = a + 1, c = a + (uint)n, d = c + 1;
            idx[k++] = a; idx[k++] = c; idx[k++] = b;
            idx[k++] = b; idx[k++] = c; idx[k++] = d;
        }
        _mesh.SetIndices(idx);
        _vertexData = new float[n * n * 6];
        int r = nb.Materials.Resolution;
        _splatIdx = new Texture2D(_gl, r, r, InternalFormat.Rgba8, PixelFormat.Rgba, PixelType.UnsignedByte);
        _splatWgt = new Texture2D(_gl, r, r, InternalFormat.Rgba8, PixelFormat.Rgba, PixelType.UnsignedByte);
        _swatchFlat = new Texture2D(_gl, r, r, InternalFormat.Rgba8, PixelFormat.Rgba, PixelType.UnsignedByte);
        _artFlat = new Texture2D(_gl, r, r, InternalFormat.Rgba8, PixelFormat.Rgba, PixelType.UnsignedByte);
        _lotMask = new Texture2D(_gl, r, r, InternalFormat.Rgba8, PixelFormat.Rgba, PixelType.UnsignedByte);
        _af = new byte[r * r * 4];
        _lotMaskVersion = -1;
        _artColours = new Vector3[TerrainMaterials.SwatchEnds];
        for (int m = 0; m < _artColours.Length; m++)
            _artColours[m] = nb.Settings.MaterialColours.TryGetValue((TerrainMaterial)m, out var col) && col.Length == 3
                ? new Vector3(col[0], col[1], col[2]) : SwatchEndColours[m].Flat;
        _swatchDark = new Texture2D(_gl, r, r, InternalFormat.Rgba8, PixelFormat.Rgba, PixelType.UnsignedByte);
        _s0 = new byte[r * r * 4];
        _s1 = new byte[r * r * 4];
        _sf = new byte[r * r * 4];
        _sd = new byte[r * r * 4];
        HeightTexture = new Texture2D(_gl, n, n, InternalFormat.R32f, PixelFormat.Red, PixelType.Float);
        _heightVersion = _splatVersion = -1;
        _heightSource = null;   // fresh textures: the next upload must be whole
        _splatSource = null;
    }

    private void UploadHeights(Heightfield hf)
    {
        int n = hf.VertexCount;
        var h = hf.Raw;
        for (int j = 0; j < n; j++)
        for (int i = 0; i < n; i++)
        {
            int v = (j * n + i) * 6;
            float hl = hf[i - 1, j], hr = hf[i + 1, j], hd = hf[i, j - 1], hu = hf[i, j + 1];
            var nrm = Vector3.Normalize(new Vector3(hl - hr, 2 * hf.Spacing, hd - hu));
            _vertexData[v] = i * hf.Spacing;
            _vertexData[v + 1] = h[j * n + i];
            _vertexData[v + 2] = j * hf.Spacing;
            _vertexData[v + 3] = nrm.X;
            _vertexData[v + 4] = nrm.Y;
            _vertexData[v + 5] = nrm.Z;
        }
        _mesh!.SetVertices(_vertexData, dynamic: true);
        HeightTexture!.Upload<float>(h);
        _heightVersion = hf.Version;
    }

    /// <summary>Marks the lots' editable areas (where the game draws its own lot ground) per material texel.</summary>
    private void UploadLotMask(Neighbourhood nb)
    {
        var m = nb.Materials;
        int res = m.Resolution;
        var mask = new byte[res * res * 4];
        foreach (var lot in nb.Lots)
        {
            var e = lot.Editable;
            int i0 = Math.Max(0, (int)MathF.Ceiling(e.X / m.Spacing)), i1 = Math.Min(res - 1, (int)((e.Right - 1) / m.Spacing));
            int j0 = Math.Max(0, (int)MathF.Ceiling(e.Y / m.Spacing)), j1 = Math.Min(res - 1, (int)((e.Bottom - 1) / m.Spacing));
            for (int j = j0; j <= j1; j++)
            for (int i = i0; i <= i1; i++) mask[(j * res + i) * 4] = 255;
        }
        _lotMask!.Upload<byte>(mask);
        _lotMaskVersion = nb.LotsVersion;
    }

    /// <summary>Uploads each texel's 4 strongest materials and their weights (renormalised to sum 255).</summary>
    private void UploadSplat(SplatMap s, (int J0, int J1) rows)
    {
        var raw = s.Raw;
        int res = s.Resolution;
        int j0 = Math.Clamp(rows.J0, 0, res - 1), j1 = Math.Clamp(rows.J1, j0, res - 1);
        Span<int> best = stackalloc int[4];
        for (int t = j0 * res; t < (j1 + 1) * res; t++)
        {
            int b = t * SplatMap.Layers;
            best.Fill(-1);
            for (int l = 0; l < SplatMap.Layers; l++)
            {
                int w = raw[b + l];
                if (w == 0) continue;
                for (int k = 0; k < 4; k++)
                {
                    if (best[k] >= 0 && raw[b + best[k]] >= w) continue;
                    for (int m = 3; m > k; m--) best[m] = best[m - 1];
                    best[k] = l;
                    break;
                }
            }
            int sum = 0;
            for (int k = 0; k < 4; k++) if (best[k] >= 0) sum += raw[b + best[k]];
            for (int k = 0; k < 4; k++)
            {
                _s0[t * 4 + k] = (byte)Math.Max(0, best[k]);
                _s1[t * 4 + k] = best[k] >= 0 && sum > 0 ? (byte)(raw[b + best[k]] * 255 / sum) : (byte)0;
            }
            if (sum == 0) _s1[t * 4] = 255;   // nothing painted: the first material
            Vector3 flat = default, dark = default, art = default;
            int swatchW = 0, grassW = 0;
            for (int k = 0; k < 4; k++)
            {
                int id = _s0[t * 4 + k], w = _s1[t * 4 + k];
                if (w == 0 || id >= TerrainMaterials.SwatchEnds) continue;
                flat += SwatchEndColours[id].Flat * (w / 255f);
                art += _artColours[id] * (w / 255f);
                dark += SwatchEndColours[id].Dark * (w / 255f);
                swatchW += w;
                if ((id & 1) == 0) grassW += w;
            }
            _sf[t * 4] = (byte)flat.X; _sf[t * 4 + 1] = (byte)flat.Y; _sf[t * 4 + 2] = (byte)flat.Z; _sf[t * 4 + 3] = (byte)Math.Min(255, swatchW);
            _af[t * 4] = (byte)Math.Min(255, art.X); _af[t * 4 + 1] = (byte)Math.Min(255, art.Y); _af[t * 4 + 2] = (byte)Math.Min(255, art.Z); _af[t * 4 + 3] = 255;
            _sd[t * 4] = (byte)dark.X; _sd[t * 4 + 1] = (byte)dark.Y; _sd[t * 4 + 2] = (byte)dark.Z; _sd[t * 4 + 3] = (byte)Math.Min(255, grassW);
        }
        if (j0 == 0 && j1 == res - 1)
        {
            // Whole: (re)allocates the textures, which a fresh texture needs before any partial update.
            _splatIdx!.Upload<byte>(_s0);
            _splatWgt!.Upload<byte>(_s1);
            _swatchFlat!.Upload<byte>(_sf);
            _artFlat!.Upload<byte>(_af);
            _swatchDark!.Upload<byte>(_sd);
        }
        else
        {
            int from = j0 * res * 4, count = (j1 - j0 + 1) * res * 4, n = j1 - j0 + 1;
            _splatIdx!.UploadRows<byte>(j0, n, _s0.AsSpan(from, count));
            _splatWgt!.UploadRows<byte>(j0, n, _s1.AsSpan(from, count));
            _swatchFlat!.UploadRows<byte>(j0, n, _sf.AsSpan(from, count));
            _artFlat!.UploadRows<byte>(j0, n, _af.AsSpan(from, count));
            _swatchDark!.UploadRows<byte>(j0, n, _sd.AsSpan(from, count));
        }
        _splatVersion = s.Version;
    }

    /// <summary>Largest grid (lines per axis) whose moved lines the overlay can draw (terrain.frag MaxGridLines).</summary>
    private const int MaxGridLines = 64;

    /// <summary>
    /// The road grid overlay's lines: a regular grid is drawn every cell size; one whose lines follow the game's lots
    /// (RoadNetwork.SetLines) gets its line positions.
    /// </summary>
    private void SetGridLines(RoadNetwork roads)
    {
        bool moved = !roads.IsRegular && roads.LinesX.Count <= MaxGridLines;
        _shader.Set("uLineCount", moved ? roads.LinesX.Count : 0);
        if (!moved) return;
        _shader.Set("uLinesX", roads.LinesX.Select(v => (float)v).ToArray());
        _shader.Set("uLinesY", roads.LinesY.Select(v => (float)v).ToArray());
    }

    public void Draw(in FrameContext f, Neighbourhood nb, SharedTextures tex, TerrainOverlayState overlay)
    {
        Sync(nb);
        _shader.Use();
        _shader.Set("uViewProj", f.ViewProjection);
        f.ApplyShadow(_shader);
        _shader.Set("uSplatScale", new Vector2(1f / nb.Materials.Spacing, nb.Materials.Resolution));
        _shader.Set("uWaterLevel", nb.Settings.WaterLevel);
        // Texture detail is sized in map pixels, not tiles: the game's art has the same per-pixel grain on every map,
        // so on the 8 px/tile expansion maps a tile holds twice as much texture as on the home maps.
        float pxScale = (float)nb.Settings.TileHalfWidthPx / 2f;
        _shader.Set("uTexScale", pxScale / 14f);
        _shader.Set("uPxScale", pxScale);
        f.Lighting.Apply(_shader);
        _shader.Set("uBrush", overlay.Brush);
        _shader.Set("uBrushColor", overlay.BrushColor);
        _shader.Set("uGridSize", (float)nb.Roads.CellSize);
        SetGridLines(nb.Roads);
        _shader.Set("uShowGrid", overlay.ShowGrid && !overlay.GridHidden ? 1f : 0f);
        tex.Materials.Bind(0);
        _shader.Set("uMaterials", 0);
        _splatIdx!.Bind(1);
        _shader.Set("uSplatIdx", 1);
        _splatWgt!.Bind(2);
        _shader.Set("uSplatWgt", 2);
        _artFlat!.Bind(12);
        _shader.Set("uArtFlat", 12);
        _lotMask!.Bind(13);
        _shader.Set("uLotMask", 13);
        // The game's lot look (palette, blades) only in the game preview: otherwise the whole map is the painted art,
        // lots included, as in the game's own background picture.
        _shader.Set("uLotLook", Source is null ? 0f : 1f);
        _swatchFlat!.Bind(9);
        _shader.Set("uSwatchFlat", 9);
        _swatchDark!.Bind(10);
        _shader.Set("uSwatchDark", 10);
        _lotWater!.Bind(11);
        _shader.Set("uLotWater", 11);
        _shader.Set("uTime", f.Time);
        foreach (var m in TerrainMaterials.MapOnly)   // swatch textures come from the game palette, untinted
        {
            _shader.Set($"uTint[{(int)m}]", nb.Settings.MaterialColours.TryGetValue(m, out var col) && col.Length == 3
                ? ProceduralTextures.TintTowards(m, col) : Vector3.One);
            _shader.Set($"uBase[{(int)m}]", ProceduralTextures.BaseColour(m));
            _shader.Set($"uGrain[{(int)m}]", nb.Settings.MaterialGrain.GetValueOrDefault(m, 1f));
        }
        tex.Macro.Bind(3);
        _shader.Set("uMacro", 3);
        tex.Ground.Palette.Bind(7);
        _shader.Set("uSwatchPalette", 7);
        tex.Ground.Blades.Bind(8);
        _shader.Set("uBlades", 8);
        _shader.Set("uBladeMapPixels", MapPixelDetail ? 1f : 0f);
        _mesh!.Draw();
    }

    public void Dispose()
    {
        _mesh?.Dispose();
        _splatIdx?.Dispose();
        _splatWgt?.Dispose();
        _swatchFlat?.Dispose();
        _swatchDark?.Dispose();
        HeightTexture?.Dispose();
        _shader.Dispose();
    }
}

/// <summary>Editor-only decorations drawn inside the terrain pass.</summary>
public sealed class TerrainOverlayState
{
    /// <summary>x, z, radius, visible (0/1).</summary>
    public Vector4 Brush { get; set; }
    public Vector4 BrushColor { get; set; } = new(1, 1, 1, 0.8f);
    /// <summary>The active tool wants the road grid.</summary>
    public bool ShowGrid { get; set; }
    /// <summary>The user hid the grid (View menu).</summary>
    public bool GridHidden { get; set; }

    public static TerrainOverlayState None { get; } = new();
}
