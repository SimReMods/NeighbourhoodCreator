using NeighbourhoodCreator.Editor.Rendering;
using NeighbourhoodCreator.Editor.Rendering.Gl;
using NeighbourhoodCreator.Core.Export;
using NeighbourhoodCreator.Core.Geometry;
using NeighbourhoodCreator.Core.Model;
using Silk.NET.OpenGL;

namespace NeighbourhoodCreator.Editor.Baking;

/// <param name="Dither15">Reduce to 15-bit colour with ordered dithering, like the game's 8-bit dithered art.</param>
public sealed record BakeOptions(int Supersample = 3, bool IncludeDecorations = true, float Time = 0, bool Dither15 = true);

/// <summary>Renders the neighbourhood through the exact game projection into 800x600 images.</summary>
public sealed class MapBaker
{
    private readonly GL _gl;
    private readonly SceneRenderer _scene;

    public MapBaker(GL gl, SceneRenderer scene)
    {
        _gl = gl;
        _scene = scene;
    }

    public RgbImage Bake(Neighbourhood nb, BakeOptions o)
    {
        int ss = Math.Clamp(o.Supersample, 1, 4);
        int w = MapProjection.MapWidth * ss, h = MapProjection.MapHeight * ss;
        using var target = new RenderTarget(_gl, w, h);
        target.Bind();
        var (dmin, dmax) = Cameras.CameraMath.DepthRange(nb);
        var vp = nb.Projection.ViewProjection(dmin, dmax);
        var clear = _scene.ClearColor;
        _scene.ClearColor = new System.Numerics.Vector3(0.16f, 0.18f, 0.2f);
        _scene.Render(nb, vp, o.Time, new SceneOptions(Decorations: o.IncludeDecorations, Overlays: false, MapPixelDetail: true));
        _scene.ClearColor = clear;
        var img = new RgbImage(w, h, target.ReadRgb());
        target.Unbind();
        var result = img.Downsample(ss);
        return o.Dither15 ? ColourQuantizer.Dither15(result) : result;
    }

    /// <summary>Frames of one water animation loop (seconds of shader time spread over <paramref name="count"/> frames).</summary>
    public IReadOnlyList<RgbImage> BakeAnimation(Neighbourhood nb, int count, float loopSeconds, BakeOptions o)
    {
        var frames = new List<RgbImage>();
        for (int i = 0; i < count; i++)
            frames.Add(Bake(nb, o with { Time = o.Time + loopSeconds * i / count }));
        return frames;
    }

    /// <summary>
    /// Writes the map background as the game names it: <c>neighborhoodul.jpg</c> plus the water animation frames
    /// <c>neighborhoodul0..N.jpg</c>.
    /// </summary>
    public IReadOnlyList<string> ExportBackground(Neighbourhood nb, string directory, int animationFrames, BakeOptions o)
    {
        Directory.CreateDirectory(directory);
        var written = new List<string>();
        var main = Bake(nb, o);
        string jpg = Path.Combine(directory, "neighborhoodul.jpg");
        main.Save(jpg);
        written.Add(jpg);
        var frames = BakeAnimation(nb, animationFrames, 6f, o);
        for (int i = 0; i < frames.Count; i++)
        {
            string f = Path.Combine(directory, $"neighborhoodul{i}.jpg");
            frames[i].Save(f);
            written.Add(f);
        }
        return written;
    }
}
