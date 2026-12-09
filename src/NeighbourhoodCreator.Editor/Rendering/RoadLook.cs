using System.Numerics;
using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Editor.Rendering;

/// <summary>How a centre-line road style is painted (all widths in tiles; colours 0..1).</summary>
/// <param name="HalfWidth">Half the road's width, from the centre line to the outer edge.</param>
/// <param name="Kerb">Width of the light kerb band at the edge (0: none).</param>
/// <param name="EdgeLineInset">Distance of a painted edge line from the road's edge (0: none).</param>
/// <param name="CentreDash">Dash period of the centre line (0: solid).</param>
/// <param name="CentreGap">Half the gap of a double centre line (0: single line).</param>
/// <param name="Softness">Edge fade in tiles (dirt tracks fade into the grass).</param>
/// <param name="Rail">Draw a guard rail of posts along the outer edge.</param>
/// <param name="KerbsThroughJunctions">Kerbs/edge lines of both roads run across junctions (as on the home map).</param>
public sealed record RoadLook(
    float HalfWidth,
    Vector3 Asphalt,
    float Grain,
    float Kerb = 0,
    Vector3 KerbOuter = default,
    Vector3 KerbInner = default,
    float EdgeLineInset = 0,
    float EdgeLineWidth = 0.35f,
    Vector3 EdgeLine = default,
    float CentreWidth = 0,
    Vector3 Centre = default,
    float CentreDash = 0,
    float CentreGap = 0,
    float Softness = 0,
    bool Rail = false,
    bool KerbsThroughJunctions = true)
{
    private static Vector3 Rgb(int r, int g, int b) => new(r / 255f, g / 255f, b / 255f);

    /// <summary>The look for a style, or null for the strip styles (Full, Narrow) drawn the old way.</summary>
    public static RoadLook? For(RoadStyle style) => style switch
    {
        // Home map (NScreen_unleashed): light kerbs fading inwards, faint dashed yellow centre line.
        RoadStyle.Classic => new(3.75f, Rgb(77, 79, 77), 0.12f, 1.25f, Rgb(156, 156, 148), Rgb(120, 117, 105),
            CentreWidth: 0.6f, Centre: Rgb(105, 105, 74), CentreDash: 2.4f),
        // Downtown: darker asphalt, thin white lines just inside the edges, solid yellow centre line, no kerb.
        RoadStyle.Downtown => new(3.6f, Rgb(80, 82, 78), 0.06f, EdgeLineInset: 0.45f, EdgeLineWidth: 0.3f, EdgeLine: Rgb(170, 170, 160),
            CentreWidth: 0.35f, Centre: Rgb(150, 132, 60)),
        // Vacation Island's lowland roads: dark asphalt with pale edges (the snowy look is SnowFor).
        RoadStyle.Island => new(3.4f, Rgb(66, 66, 68), 0.12f, 0.6f, Rgb(122, 122, 120), Rgb(82, 82, 82), KerbsThroughJunctions: false),
        // Studio Town: plain dark asphalt, no markings.
        RoadStyle.Studio => new(4.0f, Rgb(54, 54, 54), 0.28f, KerbsThroughJunctions: false),
        // Magic Town: a narrow brown dirt track fading into the grass.
        RoadStyle.Dirt => new(1.4f, Rgb(70, 60, 28), 0.25f, Softness: 0.5f, KerbsThroughJunctions: false),
        _ => null,
    };

    /// <summary>The look a style takes on snow-covered ground, or null when it does not change.</summary>
    public static RoadLook? SnowFor(RoadStyle style) => style switch
    {
        // Vacation Island's mountain road: pale grey concrete with darker edges, a snowy streak down the middle and a
        // guard rail on the outside.
        // Smooth grey concrete with a lighter streak down the middle and a darker edge (as the picture).
        RoadStyle.Island => new(3.4f, Rgb(140, 141, 138), 0.15f, 0.35f, Rgb(104, 98, 88), Rgb(128, 129, 126),
            CentreWidth: 3.0f, Centre: Rgb(162, 164, 160), Softness: 0.2f, Rail: true, KerbsThroughJunctions: false),
        _ => null,
    };
}
