using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Core.Generation;

/// <summary>
/// Empty, flat maps for each of the game's neighbourhood maps (the original 1.0 map, Downtown, Vacation Island, Studio
/// Town, Magic Town; Old Town is the default): the map's world size, map scale, projection, ground and water heights,
/// road style and colours as in the game.
/// </summary>
public static class RegionNeighbourhood
{
    /// <summary>How one game map is set up.</summary>
    private sealed record RegionSetup(
        double TileHalfWidthPx, int WorldTiles, int HeightSpacing, float[] ProjectionOffset, float GroundHeight, float WaterLevel,
        RoadStyle RoadStyle, (string Material, int[] Rgb)[] Colours, (string Material, float Grain)[] Grain,
        int[]? WaterColour);

    /// <summary>The regions besides Old Town, in menu order.</summary>
    public static IReadOnlyList<NeighbourhoodRegion> Available { get; } =
    [
        NeighbourhoodRegion.Main, NeighbourhoodRegion.Downtown, NeighbourhoodRegion.VacationIsland,
        NeighbourhoodRegion.StudioTown, NeighbourhoodRegion.MagicTown,
    ];

    /// <summary>Trees on the expansion and original maps are drawn lighter than Old Town's.</summary>
    private const float TreeBrightness = 1.6f;

    private static RegionSetup Setup(NeighbourhoodRegion region) => region switch
    {
        NeighbourhoodRegion.Main => new(2.0, 594, 2, [4.2f, -0.81f], 4.0f, 2.6f, RoadStyle.Classic,
            [("Sand", [156, 132, 99]), ("Rock", [111, 112, 104]),
             ("DryGrass", [90, 95, 41]), ("Grass", [72, 94, 38])],
            [("Grass", 0.79f), ("DryGrass", 0.84f)],
            [46, 48, 69]),
        NeighbourhoodRegion.Downtown => new(4.0, 330, 1, [1.01f, -1.85f], 4.0f, 2.6f, RoadStyle.Downtown,
            [("Sand", [183, 169, 129]), ("Rock", [114, 113, 109]),
             ("DryGrass", [90, 100, 45]), ("Grass", [74, 96, 43])],
            [("DryGrass", 0.16f), ("Grass", 0.38f), ("Sand", 0.59f)],
            [47, 59, 100]),
        NeighbourhoodRegion.VacationIsland => new(4.0, 330, 1, [0f, 0f], 4.0f, 2.6f, RoadStyle.Island,
            [("Sand", [223, 213, 164]), ("Rock", [114, 116, 99]),
             ("Grass", [64, 98, 38]), ("DryGrass", [98, 96, 75]), ("Snow", [218, 232, 253])],
            [("Snow", 2.9f), ("Sand", 0.77f)],
            [46, 62, 103]),
        NeighbourhoodRegion.StudioTown => new(4.0, 330, 1, [-4.06f, -4.06f], 4.0f, 0.0f, RoadStyle.Studio,
            [("Concrete", [144, 147, 134]), ("Brick", [186, 133, 124]),
             ("Pavers", [245, 212, 153]), ("Grass", [56, 95, 39])],
            [("Concrete", 2.1f), ("Grass", 2.7f), ("Pavers", 2.7f), ("Brick", 1.8f)],
            null),
        NeighbourhoodRegion.MagicTown => new(4.0, 330, 1, [0f, 0f], 4.0f, 2.6f, RoadStyle.Dirt,
            [("Rock", [79, 79, 74]), ("Grass", [61, 67, 43]),
             ("LushGrass", [55, 96, 36]), ("Clay", [120, 92, 37])],
            [("Grass", 1.39f), ("Clay", 1.57f), ("LushGrass", 1.54f)],
            [29, 43, 75]),
        _ => throw new ArgumentOutOfRangeException(nameof(region), region, "no setup for this region"),
    };

    /// <summary>
    /// An empty, flat map for <paramref name="region"/>: its size, map scale, projection, ground and water heights,
    /// road style and colours as on the game's map, with no terrain, roads, plants or lots.
    /// </summary>
    public static Neighbourhood BuildFlat(NeighbourhoodRegion region)
    {
        if (region == NeighbourhoodRegion.OldTown) return Neighbourhood.CreateFlat();   // the default map is Old Town's
        var s = Setup(region);
        var settings = new NeighbourhoodSettings
        {
            Region = region,
            TileHalfWidthPx = s.TileHalfWidthPx,
            ProjectionOffset = [.. s.ProjectionOffset],
            BaseHeight = s.GroundHeight,
            WaterLevel = s.WaterLevel,
            RoadStyle = s.RoadStyle,
            WaterColour = s.WaterColour is { } w ? [.. w] : null,
            TreeBrightness = TreeBrightness,
        };
        foreach (var (m, rgb) in s.Colours) settings.MaterialColours[TerrainMaterials.Parse(m)] = [.. rgb];
        foreach (var (m, k) in s.Grain) settings.MaterialGrain[TerrainMaterials.Parse(m)] = k;
        return Neighbourhood.CreateFlat(settings, s.WorldTiles, s.HeightSpacing);
    }
}
