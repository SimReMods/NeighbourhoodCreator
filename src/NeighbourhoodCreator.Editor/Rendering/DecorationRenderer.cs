using System.Numerics;
using NeighbourhoodCreator.Editor.Rendering.Gl;
using NeighbourhoodCreator.Core.Editing;
using NeighbourhoodCreator.Core.Model;
using Silk.NET.OpenGL;

namespace NeighbourhoodCreator.Editor.Rendering;

/// <summary>
/// Instanced rendering of decorations standing on the terrain. Plants use their real 3D model (see
/// <see cref="PlantModels"/>) up close and a pre-rendered picture of it (<see cref="PlantImpostor"/>) once they
/// are small on screen, the way the game draws them as sprites. Rocks and plants without a model use the
/// procedural mesh of their <see cref="DecorationKind"/>. Map props (<see cref="MapPropModels"/>) are few and big,
/// so they are always drawn as models, lit softly like the game's painted buildings.
/// </summary>
public sealed class DecorationRenderer : IDisposable
{
    /// <summary>Per instance: x, y, z, scale, rotation, tilt x, tilt z, tint (decoration.vert, pick.vert, impostor.vert).</summary>
    private const int InstanceFloats = 8;
    /// <summary>One instance at the origin, unturned (thumbnails and pictures).</summary>
    private static readonly float[] AtOrigin = [0, 0, 0, 1, 0, 0, 0, 1];
    /// <summary>Plants shorter than this on screen are drawn as pictures.</summary>
    public const float ModelMinPixels = 90;

    private sealed record Plant(GpuMesh Model, GpuMesh Billboard, PlantImpostor Picture, float Frost)
    {
        /// <summary>All instances (see <see cref="InstanceFloats"/>); only the ones big on screen go to the model.</summary>
        public float[] Instances = [];
        public Matrix4x4 ModelFor;
        public int ModelCount = -1;
    }

    private readonly GL _gl;
    private readonly ShaderProgram _shader, _impostorShader, _pickShader;
    // Per prop model: its instances as drawn, and the same with the prop's index + 1 in the tint slot (picking).
    private readonly Dictionary<MapPropType, (float[] Draw, float[] Pick)> _propInstances = new();
    private uint _pickFbo, _pickColour, _pickDepth;
    private readonly SceneLighting _bakeLighting = new();
    private readonly Dictionary<DecorationKind, GpuMesh> _kindMeshes = new();
    private readonly Dictionary<(uint, PlantLook), Plant> _plants = new();
    private readonly Dictionary<MapPropType, PropModel?> _props = new();
    private readonly Dictionary<MapPropType, PropModel> _previews = new();
    private readonly TextureCache _textures;
    private int _decoVersion = -1, _terrainVersion = -1, _modelsVersion = -1;
    private Neighbourhood? _bound;

    public DecorationRenderer(GL gl)
    {
        _gl = gl;
        _shader = ShaderProgram.FromResources(gl, "decoration");
        _impostorShader = ShaderProgram.FromResources(gl, "impostor");
        _pickShader = ShaderProgram.FromResources(gl, "pick");
        _textures = new TextureCache(gl);
        foreach (var kind in Enum.GetValues<DecorationKind>())
            _kindMeshes[kind] = NewMesh(DecorationMeshes.Build(kind));
    }

    private GpuMesh NewMesh(float[] vertices)
    {
        var mesh = new GpuMesh(_gl, 9, new VertexAttribute(0, 3, 0), new VertexAttribute(1, 3, 3), new VertexAttribute(2, 3, 6));
        mesh.SetVertices(vertices);
        mesh.DefineInstanceLayout(InstanceFloats, new VertexAttribute(3, 4, 0), new VertexAttribute(4, 4, 4));
        return mesh;
    }

    private GpuMesh NewBillboard()
    {
        var quad = new GpuMesh(_gl, 2, new VertexAttribute(0, 2, 0));
        quad.SetVertices([0, 0, 1, 0, 1, 1, 0, 0, 1, 1, 0, 1]);
        quad.DefineInstanceLayout(InstanceFloats, new VertexAttribute(3, 4, 0), new VertexAttribute(4, 4, 4));
        return quad;
    }

    private Plant? PlantFor(uint guid, PlantLook wanted)
    {
        if (guid == 0 || PlantModels.Resolve(guid, wanted) is not { } look) return null;
        // Winter trees are frosted a little more than their models (the game's snowy pines are white-tipped).
        float frost = wanted == PlantLook.Winter ? 0.25f : 0f;
        if (_plants.TryGetValue((guid, wanted), out var plant)) return plant;
        if (PlantModels.Load(guid, look) is not { } vertices) return null;
        var model = NewMesh(vertices);
        model.SetInstances(AtOrigin);
        _shader.Use();
        _shader.Set("uFrost", frost);
        var picture = PlantImpostor.Bake(_gl, _shader, _bakeLighting, model, vertices);
        // No instances until the next Sync fills them (a thumbnail asked for between syncs must not stand on the map).
        model.SetInstances([]);
        return _plants[(guid, wanted)] = new Plant(model, NewBillboard(), picture, frost);
    }

    private readonly Dictionary<MapPropType, PlantImpostor?> _propPictures = new();

    /// <summary>A plant's picture from the map's viewing angle, for catalogue thumbnails (null: no model).</summary>
    public PlantImpostor? PlantThumbnail(uint guid, PlantLook look = PlantLook.Summer) => PlantFor(guid, look)?.Picture;

    /// <summary>A map prop's picture from the map's viewing angle, for catalogue thumbnails (null: no model).</summary>
    public PlantImpostor? PropThumbnail(MapPropType type)
    {
        if (_propPictures.TryGetValue(type, out var cached)) return cached;
        if (NewPropModel(type) is not { } model) return _propPictures[type] = null;
        using (model)
        {
            model.SetInstances(AtOrigin);
            _shader.Use();
            _shader.Set("uSoftLight", 1f);
            var picture = PlantImpostor.Bake(_gl, _shader, _bakeLighting, () => model.Draw(_shader), model.Vertices, baked: false);
            _shader.Set("uSoftLight", 0f);
            return _propPictures[type] = picture;
        }
    }

    private int _warmed;

    /// <summary>
    /// Renders catalogue prop thumbnails ahead of the Props palette asking for them, for up to
    /// <paramref name="budgetMs"/> this frame. False once every one is ready.
    /// </summary>
    public bool WarmUpThumbnails(double budgetMs)
    {
        var props = MapPropCatalog.Default.Props;
        if (_warmed >= props.Count) return false;
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        while (_warmed < props.Count && System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds < budgetMs)
            PropThumbnail(props[_warmed++]);
        return _warmed < props.Count;
    }

    /// <summary>A prop drawn this frame without being part of the map: the Decorate tool's placement ghost.</summary>
    public Decoration? Preview { get; set; }

    private PropModel? NewPropModel(MapPropType type) =>
        MapPropModels.Parts(type) is { } parts ? new PropModel(_gl, parts, NewMesh, _textures) : null;

    private PropModel? PropFor(MapPropType? type)
    {
        if (type is null) return null;
        if (_props.TryGetValue(type, out var model)) return model;
        return _props[type] = NewPropModel(type);
    }

    /// <summary>
    /// Frees the models, ghosts and pictures of imported models the map no longer has (removed, undone, or another
    /// map opened). Their textures stay in the cache, keyed by content, for a model imported again.
    /// </summary>
    private void DropUnusedCustomModels(Neighbourhood nb)
    {
        bool Unused(MapPropType t) => t.Custom is { } m && !nb.CustomModels.Items.Contains(m);
        foreach (var t in _props.Keys.Where(Unused).ToList())
        {
            _props[t]?.Dispose();
            _props.Remove(t);
        }
        foreach (var t in _previews.Keys.Where(Unused).ToList())
        {
            _previews[t].Dispose();
            _previews.Remove(t);
        }
        foreach (var t in _propPictures.Keys.Where(Unused).ToList())
        {
            _propPictures[t]?.Dispose();
            _propPictures.Remove(t);
        }
    }

    private void Sync(Neighbourhood nb)
    {
        if (ReferenceEquals(nb, _bound) && nb.Decorations.Version == _decoVersion && nb.Terrain.Version == _terrainVersion &&
            nb.CustomModels.Version == _modelsVersion) return;
        if (!ReferenceEquals(nb, _bound) || nb.CustomModels.Version != _modelsVersion) DropUnusedCustomModels(nb);
        _bound = nb;
        _modelsVersion = nb.CustomModels.Version;
        _decoVersion = nb.Decorations.Version;
        _terrainVersion = nb.Terrain.Version;

        var kinds = _kindMeshes.Keys.ToDictionary(k => k, _ => new List<float>());
        var plants = new Dictionary<(uint, PlantLook), List<float>>();
        foreach (var key in _plants.Keys) plants[key] = [];
        var props = _props.Keys.ToDictionary(k => k, _ => new List<float>());
        var picks = _props.Keys.ToDictionary(k => k, _ => new List<float>());
        int index = -1;
        foreach (var d in nb.Decorations.Items)
        {
            index++;
            if (d.IsProp && nb.PropType(d.Prop) is { } type && PropFor(type) is not null)
            {
                if (!props.TryGetValue(type, out var placed)) props[type] = placed = [];
                if (!picks.TryGetValue(type, out var picked)) picks[type] = picked = [];
                float baseY = MapPropPlacer.BaseHeight(nb, d);
                placed.AddRange(Instance(d, baseY, 1f));
                picked.AddRange(Instance(d, baseY, index + 1));
                continue;
            }
            var plant = PlantFor(d.Plant, d.Look);
            float y = nb.Terrain.Sample(d.X, d.Z);
            if (plant is not null)
            {
                if (!plants.TryGetValue((d.Plant, d.Look), out var list)) plants[(d.Plant, d.Look)] = list = [];
                // Real models carry their own colours: only a slight per-instance tint.
                list.AddRange(Instance(d, y - 0.02f, (0.96f + 0.03f * d.Variant) * nb.Settings.TreeBrightness));
            }
            else kinds[d.Kind].AddRange(Instance(d, y - 0.1f, 0.85f + 0.1f * d.Variant));
        }
        foreach (var (kind, data) in kinds) _kindMeshes[kind].SetInstances(data.ToArray());
        _propInstances.Clear();
        foreach (var (type, data) in props)
        {
            var draw = data.ToArray();
            _props[type]?.SetInstances(draw);
            _propInstances[type] = (draw, picks[type].ToArray());
        }
        foreach (var (key, data) in plants)
        {
            var arr = data.ToArray();
            var plant = _plants[key];
            plant.Instances = arr;
            plant.ModelCount = -1;   // re-pick the close-up models
            plant.Billboard.SetInstances(arr);
        }
    }

    /// <summary>A decoration's instance standing at height <paramref name="y"/>, with <paramref name="tint"/> (or a pick id).</summary>
    private static float[] Instance(Decoration d, float y, float tint) => [d.X, y, d.Z, d.Scale, d.Rotation, d.RotationX, d.RotationZ, tint];

    public void Draw(in FrameContext f, Neighbourhood nb)
    {
        using (FrameProfiler.Section("  decorations sync")) Sync(nb);
        Span<int> vp = stackalloc int[4];
        _gl.GetInteger(GetPName.Viewport, vp);
        var viewport = new Vector2(vp[2], vp[3]);

        _shader.Use();
        _shader.Set("uViewProj", f.ViewProjection);
        _shader.Set("uViewport", viewport);
        f.Lighting.Apply(_shader);
        _shader.Set("uBaked", 0f);
        _shader.Set("uFrost", 0f);
        _shader.Set("uLodPixels", 0f);
        _shader.Set("uTextured", 0f);
        foreach (var mesh in _kindMeshes.Values) mesh.Draw();
        DrawProps(nb);
        _shader.Set("uBaked", 1f);
        _shader.Set("uLodPixels", ModelMinPixels);
        foreach (var p in _plants.Values)
        {
            if (UpdateCloseUps(p, f.ViewProjection, viewport) == 0) continue;
            _shader.Set("uModelHeight", p.Picture.Height);
            _shader.Set("uFrost", p.Frost);
            p.Model.Draw();
        }

        Matrix4x4.Invert(f.ViewProjection, out var inverse);
        _gl.GetInteger(GetPName.Samples, out int samples);
        bool msaa = samples > 1;
        if (msaa) _gl.Enable(EnableCap.SampleAlphaToCoverage);
        _impostorShader.Use();
        _impostorShader.Set("uViewProj", f.ViewProjection);
        _impostorShader.Set("uInvViewProj", inverse);
        _impostorShader.Set("uViewport", viewport);
        _impostorShader.Set("uLodPixels", ModelMinPixels);
        _impostorShader.Set("uAlphaCut", msaa ? 0.05f : 0.08f);
        _impostorShader.Set("uPicture", 0);
        _gl.ActiveTexture(TextureUnit.Texture0);
        foreach (var p in _plants.Values)
        {
            _gl.BindTexture(TextureTarget.Texture2D, p.Picture.Texture);
            _impostorShader.Set("uSize", p.Picture.Size);
            _impostorShader.Set("uAnchor", p.Picture.Anchor);
            _impostorShader.Set("uModelHeight", p.Picture.Height);
            p.Billboard.Draw();
        }
        if (msaa) _gl.Disable(EnableCap.SampleAlphaToCoverage);
    }

    /// <summary>
    /// The map prop drawn at <paramref name="cursor"/> (window points), as an index into the decorations, or -1: the
    /// props are drawn with their index into a one-pixel integer target framed on the cursor, so the pick follows the
    /// models' real shapes (the terrain does not hide them).
    /// </summary>
    public unsafe int PickProp(Neighbourhood nb, Matrix4x4 viewProjection, Vector2 viewport, Vector2 cursor)
    {
        Sync(nb);
        if (_propInstances.Count == 0 || viewport.X <= 0 || viewport.Y <= 0) return -1;
        EnsurePickTarget();

        // Frame the cursor's pixel: NDC is scaled so that pixel fills the whole one-pixel target.
        float cx = cursor.X / viewport.X * 2 - 1, cy = 1 - cursor.Y / viewport.Y * 2;
        var frame = new Matrix4x4(viewport.X, 0, 0, 0, 0, viewport.Y, 0, 0, 0, 0, 1, 0, -viewport.X * cx, -viewport.Y * cy, 0, 1);

        _gl.GetInteger(GetPName.DrawFramebufferBinding, out int savedFbo);
        Span<int> savedViewport = stackalloc int[4];
        _gl.GetInteger(GetPName.Viewport, savedViewport);
        bool depthTest = _gl.IsEnabled(EnableCap.DepthTest), blend = _gl.IsEnabled(EnableCap.Blend);

        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _pickFbo);
        _gl.Viewport(0, 0, 1, 1);
        _gl.Enable(EnableCap.DepthTest);
        _gl.Disable(EnableCap.Blend);
        uint zero = 0;
        _gl.ClearBuffer(BufferKind.Color, 0, &zero);
        _gl.Clear(ClearBufferMask.DepthBufferBit);
        _pickShader.Use();
        _pickShader.Set("uViewProj", viewProjection * frame);
        foreach (var (type, (draw, pick)) in _propInstances)
        {
            if (_props.GetValueOrDefault(type) is not { } model) continue;
            model.SetInstances(pick);
            model.Draw(_pickShader);
            model.SetInstances(draw);
        }
        uint picked = 0;
        _gl.ReadPixels(0, 0, 1, 1, PixelFormat.RedInteger, PixelType.UnsignedInt, &picked);

        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, (uint)savedFbo);
        _gl.Viewport(savedViewport[0], savedViewport[1], (uint)savedViewport[2], (uint)savedViewport[3]);
        if (!depthTest) _gl.Disable(EnableCap.DepthTest);
        if (blend) _gl.Enable(EnableCap.Blend);
        return (int)picked - 1;
    }

    private unsafe void EnsurePickTarget()
    {
        if (_pickFbo != 0) return;
        _pickFbo = _gl.GenFramebuffer();
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _pickFbo);
        _pickColour = _gl.GenRenderbuffer();
        _gl.BindRenderbuffer(RenderbufferTarget.Renderbuffer, _pickColour);
        _gl.RenderbufferStorage(RenderbufferTarget.Renderbuffer, InternalFormat.R32ui, 1, 1);
        _gl.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, RenderbufferTarget.Renderbuffer, _pickColour);
        _pickDepth = _gl.GenRenderbuffer();
        _gl.BindRenderbuffer(RenderbufferTarget.Renderbuffer, _pickDepth);
        _gl.RenderbufferStorage(RenderbufferTarget.Renderbuffer, InternalFormat.DepthComponent24, 1, 1);
        _gl.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment, RenderbufferTarget.Renderbuffer, _pickDepth);
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
    }

    /// <summary>
    /// Gives the plant's model only the instances big enough on screen to be drawn as a model (the shader makes the
    /// final choice; this keeps thousands of small trees from running the whole model through the GPU every frame).
    /// Redone when the camera or the instances change. Returns how many.
    /// </summary>
    private static int UpdateCloseUps(Plant p, Matrix4x4 viewProj, Vector2 viewport)
    {
        if (p.ModelCount >= 0 && p.ModelFor == viewProj) return p.ModelCount;
        var src = p.Instances;
        var close = new List<float>();
        float height = p.Picture.Height;
        for (int k = 0; k + InstanceFloats <= src.Length; k += InstanceFloats)
        {
            var a = Vector4.Transform(new Vector4(src[k], src[k + 1], src[k + 2], 1), viewProj);
            var b = Vector4.Transform(new Vector4(src[k], src[k + 1] + height * src[k + 3], src[k + 2], 1), viewProj);
            if (a.W <= 0.01f && b.W <= 0.01f) continue;                      // behind the camera
            float pixels = MathF.Abs(b.Y / MathF.Max(b.W, 0.01f) - a.Y / MathF.Max(a.W, 0.01f)) * viewport.Y * 0.5f;
            if (pixels < ModelMinPixels * 0.7f) continue;                    // a picture (margin for the shader's test)
            float nx = a.X / MathF.Max(a.W, 0.01f), ny = a.Y / MathF.Max(a.W, 0.01f);
            if (nx < -1.5f || nx > 1.5f || ny < -1.5f || ny > 2.5f) continue; // well off screen
            close.AddRange(src.AsSpan(k, InstanceFloats));
        }
        p.Model.SetInstances(close.ToArray());
        p.ModelFor = viewProj;
        return p.ModelCount = close.Count / InstanceFloats;
    }

    /// <summary>
    /// Draws everything that casts a shadow into the sun's depth map: props and rocks as models, plants as their
    /// pictures turned to face the sun (cheap for thousands of trees, and the cut-out leaves give a soft canopy).
    /// </summary>
    public void DrawShadowCasters(Neighbourhood nb, Matrix4x4 sunViewProjection, int size)
    {
        using (FrameProfiler.Section("  decorations sync")) Sync(nb);
        var viewport = new Vector2(size, size);
        _shader.Use();
        _shader.Set("uViewProj", sunViewProjection);
        _shader.Set("uViewport", viewport);
        _shader.Set("uLodPixels", 0f);
        _shader.Set("uTextured", 0f);
        foreach (var mesh in _kindMeshes.Values) mesh.Draw();
        foreach (var model in _props.Values) model?.Draw(_shader);

        Matrix4x4.Invert(sunViewProjection, out var inverse);
        _impostorShader.Use();
        _impostorShader.Set("uViewProj", sunViewProjection);
        _impostorShader.Set("uInvViewProj", inverse);
        _impostorShader.Set("uViewport", viewport);
        _impostorShader.Set("uLodPixels", 1e9f);   // always the picture
        _impostorShader.Set("uAlphaCut", 0.35f);
        _impostorShader.Set("uPicture", 0);
        _gl.ActiveTexture(TextureUnit.Texture0);
        foreach (var p in _plants.Values)
        {
            _gl.BindTexture(TextureTarget.Texture2D, p.Picture.Texture);
            _impostorShader.Set("uSize", p.Picture.Size);
            _impostorShader.Set("uAnchor", p.Picture.Anchor);
            _impostorShader.Set("uModelHeight", p.Picture.Height);
            p.Billboard.Draw();
        }
    }

    private PropModel? _sign;
    private bool _signLoaded;

    /// <summary>
    /// The game's "Sims" sign (see <see cref="SimsSign"/>), standing where the game shows it. Its face is lit so it
    /// keeps the picture's colours.
    /// </summary>
    public void DrawSimsSign(in FrameContext f, Neighbourhood nb)
    {
        if (!_signLoaded)
        {
            _signLoaded = true;
            string path = Path.Combine(AppContext.BaseDirectory, "Assets", "SimsSign", "sims_sign.obj");
            if (File.Exists(path)) _sign = new PropModel(_gl, ObjReader.Read(path), NewMesh, _textures);
        }
        if (_sign is null) return;
        var o = SimsSign.Origin(nb);
        float faceLight = 0.72f + 0.4f * MathF.Max(-f.Lighting.SunDirection.X, 0);
        _sign.SetInstances([o.X, o.Y, o.Z, SimsSign.Scale(nb), 0, 0, 0, 1 / faceLight]);
        Span<int> vp = stackalloc int[4];
        _gl.GetInteger(GetPName.Viewport, vp);
        _shader.Use();
        _shader.Set("uViewProj", f.ViewProjection);
        _shader.Set("uViewport", new Vector2(vp[2], vp[3]));
        f.Lighting.Apply(_shader);
        _shader.Set("uBaked", 0f);
        _shader.Set("uFrost", 0f);
        _shader.Set("uLodPixels", 0f);
        _shader.Set("uSoftLight", 1f);
        _sign.Draw(_shader);
        _shader.Set("uSoftLight", 0f);
    }

    private void DrawProps(Neighbourhood nb)
    {
        _shader.Set("uSoftLight", 1f);
        foreach (var model in _props.Values) model?.Draw(_shader);
        if (Preview is { IsProp: true } p && nb.PropType(p.Prop) is { } type)
        {
            if (!_previews.TryGetValue(type, out var ghost) && NewPropModel(type) is { } made) _previews[type] = ghost = made;
            if (ghost is not null)
            {
                ghost.SetInstances(Instance(p, MapPropPlacer.BaseHeight(nb, p.X, p.Z), 1.15f));
                ghost.Draw(_shader);
            }
        }
        _shader.Set("uSoftLight", 0f);
    }

    public void Dispose()
    {
        foreach (var m in _kindMeshes.Values) m.Dispose();
        foreach (var m in _props.Values) m?.Dispose();
        foreach (var m in _previews.Values) m.Dispose();
        _sign?.Dispose();
        _textures.Dispose();
        foreach (var pic in _propPictures.Values) pic?.Dispose();
        foreach (var p in _plants.Values)
        {
            p.Model.Dispose();
            p.Billboard.Dispose();
            p.Picture.Dispose();
        }
        _shader.Dispose();
        _impostorShader.Dispose();
        _pickShader.Dispose();
        if (_pickFbo != 0)
        {
            _gl.DeleteFramebuffer(_pickFbo);
            _gl.DeleteRenderbuffer(_pickColour);
            _gl.DeleteRenderbuffer(_pickDepth);
        }
    }
}
