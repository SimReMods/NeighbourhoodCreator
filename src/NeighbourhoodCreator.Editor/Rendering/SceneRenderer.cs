using NeighbourhoodCreator.Core.Model;
using NeighbourhoodCreator.Editor.Rendering.Gl;
using Silk.NET.OpenGL;

namespace NeighbourhoodCreator.Editor.Rendering;

/// <summary>What to include in a frame. Bakes turn the editor-only parts off.</summary>
/// <param name="MapPixelDetail">Bakes: fine ground detail (the game's blades) in map pixels, as on the 800x600 map;
/// otherwise in screen pixels, as the game draws them in its lot view.</param>
/// <param name="SimsSign">The game's own "Sims" sign, on the maps that show it (never baked: the game adds it).</param>
public sealed record SceneOptions(bool Decorations = true, bool Roads = true, bool Water = true, bool Overlays = true,
    bool MapPixelDetail = false, bool SimsSign = false);

/// <summary>Composes the terrain, roads, decorations, water and editor overlays into a frame.</summary>
public sealed class SceneRenderer : IDisposable
{
    private readonly GL _gl;
    public SharedTextures Textures { get; }
    public TerrainRenderer Terrain { get; }
    public RoadRenderer Roads { get; }
    public DecorationRenderer Decorations { get; }
    public WaterRenderer Water { get; }
    public OverlayRenderer Overlay { get; }
    public SceneLighting Lighting { get; } = new();
    public TerrainOverlayState TerrainOverlay { get; } = new();

    public System.Numerics.Vector3 ClearColor { get; set; } = new(0.16f, 0.18f, 0.2f);

    public SceneRenderer(GL gl)
    {
        _gl = gl;
        FrameProfiler.Gl = gl;
        Textures = new SharedTextures(gl);
        Terrain = new TerrainRenderer(gl);
        Roads = new RoadRenderer(gl);
        Decorations = new DecorationRenderer(gl);
        Water = new WaterRenderer(gl);
        Overlay = new OverlayRenderer(gl);
    }

    private ShadowMap? _shadow;
    private float _top;
    private int _topVersion = -1;
    private Neighbourhood? _topOf;

    /// <summary>Sun shadows under trees and props (on by default).</summary>
    public bool Shadows { get; set; } = true;

    public void Render(Neighbourhood nb, System.Numerics.Matrix4x4 viewProjection, float time, SceneOptions options)
    {
        ShadowMap? shadow = null;
        if (Shadows && options.Decorations)
        {
            shadow = _shadow ??= new ShadowMap(_gl);
            if (_topVersion != nb.Terrain.Version || !ReferenceEquals(_topOf, nb))
            {
                float max = float.MinValue;
                foreach (float h in nb.Terrain.Raw) max = MathF.Max(max, h);
                (_top, _topVersion, _topOf) = (max, nb.Terrain.Version, nb);
            }
            float top = _top + 40;   // tall props (water towers, the arch bridge) included
            shadow.Fit(Lighting.SunDirection, new System.Numerics.Vector3(0, nb.Settings.WaterLevel - 4, 0),
                new System.Numerics.Vector3(nb.WorldSize, top, nb.WorldSize));
            using var _ = FrameProfiler.Section("shadow map");
            var saved = shadow.Begin();
            Decorations.DrawShadowCasters(nb, shadow.ViewProjection, shadow.Size);
            shadow.End(saved);
        }
        var f = new FrameContext(viewProjection, Lighting, time, shadow);
        _gl.ClearColor(ClearColor.X, ClearColor.Y, ClearColor.Z, 1);
        _gl.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
        _gl.Enable(EnableCap.DepthTest);
        _gl.DepthFunc(DepthFunction.Lequal);
        _gl.Disable(EnableCap.CullFace);

        Terrain.MapPixelDetail = options.MapPixelDetail;
        Water.MapPixelDetail = options.MapPixelDetail;
        using (FrameProfiler.Section("terrain")) Terrain.Draw(f, nb, Textures, options.Overlays ? TerrainOverlay : TerrainOverlayState.None);
        using (FrameProfiler.Section("roads")) if (options.Roads) Roads.Draw(f, nb, Textures);
        using (FrameProfiler.Section("decorations")) if (options.Decorations) Decorations.Draw(f, nb);
        if (options.SimsSign && Core.Model.SimsSign.ShownOn(nb.Settings.Region)) Decorations.DrawSimsSign(f, nb);
        using (FrameProfiler.Section("water")) if (options.Water) Water.Draw(f, nb, Textures, Terrain.HeightTexture!);
        using (FrameProfiler.Section("overlay")) if (options.Overlays) Overlay.Draw(f);
        else Overlay.Discard();
        _gl.Disable(EnableCap.DepthTest);
    }

    public void Dispose()
    {
        Textures.Dispose();
        Terrain.Dispose();
        Roads.Dispose();
        Decorations.Dispose();
        Water.Dispose();
        Overlay.Dispose();
        _shadow?.Dispose();
    }
}
