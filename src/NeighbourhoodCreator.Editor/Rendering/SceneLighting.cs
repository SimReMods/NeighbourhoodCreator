using System.Numerics;
using NeighbourhoodCreator.Editor.Rendering.Gl;
using NeighbourhoodCreator.Core.Geometry;

namespace NeighbourhoodCreator.Editor.Rendering;

/// <summary>Sun and ambient shared by all lit passes. The sun comes from the viewer's upper-left, like the game's art.</summary>
public sealed class SceneLighting
{
    public Vector3 SunDirection { get; set; } = Vector3.Normalize(-MapProjection.ViewDirection
        - MapProjection.ScreenRight * 0.6f + Vector3.UnitY * 0.7f);
    public Vector3 SunColor { get; set; } = new(0.55f, 0.53f, 0.48f);
    public Vector3 Ambient { get; set; } = new(0.58f, 0.60f, 0.64f);

    public void Apply(ShaderProgram p)
    {
        p.Set("uSunDir", SunDirection);
        p.Set("uSunColor", SunColor);
        p.Set("uAmbient", Ambient);
    }
}
