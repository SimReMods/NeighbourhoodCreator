using System.Numerics;
using NeighbourhoodCreator.Core.Geometry;

namespace NeighbourhoodCreator.Core.Model;

/// <summary>How roads are drawn on the map. Classic matches the home neighbourhood's art: a 7.5-tile road with light
/// kerbs and a faint centre line, round bends and rounded dead ends, grass on the rest of the 11-tile strip.
/// The others match the expansion maps: Downtown (dark asphalt, white edge lines, yellow centre line),
/// Island (Vacation Island's grey mountain road with a guard rail), Studio (Studio Town's plain dark asphalt) and
/// Dirt (Magic Town's dirt track).</summary>
public enum RoadStyle { Full, Narrow, Classic, Downtown, Island, Studio, Dirt }

/// <summary>
/// The game's neighbourhood views. The home views draw lots at ~4 px per tile (tiles 4x2 px); the four expansion
/// regions show the 512 thumbnails at full size, ~8 px per tile (tiles 8x4 px). House numbers per region are
/// listed in <see cref="RegionInfo"/>.
/// </summary>
public enum NeighbourhoodRegion { OldTown, Main, Downtown, VacationIsland, StudioTown, MagicTown }

public static class RegionInfo
{
    /// <summary>Half a tile diamond's width on that region's map.</summary>
    public static double TileHalfWidthPx(NeighbourhoodRegion r) => r is NeighbourhoodRegion.OldTown or NeighbourhoodRegion.Main ? 2.0 : 4.0;

    /// <summary>
    /// The margins a new lot gets on that map: on the home maps the 11-tile road strip and 2 tiles at the sides and
    /// back (the game's own lots there vary, mostly 5 at the sides; 2 packs lots tighter). The expansion maps' lots have no road strip;
    /// their margins, front (the lot's road edge) / side / back / other side: Downtown a 1-tile ring with its locked
    /// road and sidewalk (7) on two adjacent sides, Studio Town 2 with 7 on the road side, Vacation Island and Magic
    /// Town about 2-3 all round.
    /// </summary>
    public static (int[] Margins, bool RoadStrip) StandardMargins(NeighbourhoodRegion r) => r switch
    {
        NeighbourhoodRegion.OldTown or NeighbourhoodRegion.Main => ([Lot.RoadStripDepth, 2, 2, 2], true),
        NeighbourhoodRegion.Downtown => ([7, 7, 1, 1], false),
        NeighbourhoodRegion.StudioTown => ([7, 2, 2, 2], false),
        NeighbourhoodRegion.VacationIsland => ([2, 2, 2, 2], false),
        _ => ([3, 3, 3, 3], false),
    };

    /// <summary>A new lot with the map's standard margins (see <see cref="StandardMargins"/>).</summary>
    public static Lot NewLot(NeighbourhoodRegion r, int houseId, int size, LotKind kind)
    {
        var (m, strip) = StandardMargins(r);
        return new Lot { HouseId = houseId, Size = size, Kind = kind, Name = houseId > 0 ? $"Lot {houseId}" : "",
            SideMargin = m[1], BackMargin = m[2], NoRoadStrip = !strip, Margins = strip ? null : m };
    }

    /// <summary>House numbers the game shows on that map; also the region's lot limit (see <see cref="HouseIdPool"/>).</summary>
    public static IReadOnlyList<int> Houses(NeighbourhoodRegion r) => HouseIdPool.For(r);

    /// <summary>
    /// Tiles per road cell on that map. The home maps' grid is a lot's 11-tile road strip; the expansion maps' lots
    /// have none, and Magic Town's dirt paths are under 3 tiles wide, so its grid is finer (paths bend in small steps
    /// and lots beside them reach the path).
    /// </summary>
    public static int RoadCellSize(NeighbourhoodRegion r) => r == NeighbourhoodRegion.MagicTown ? 4 : Lot.RoadStripDepth;

    public static string DisplayName(NeighbourhoodRegion r) => r switch
    {
        NeighbourhoodRegion.OldTown => "Old Town (Unleashed home)",
        NeighbourhoodRegion.Main => "Original neighbourhood (1.0)",
        NeighbourhoodRegion.Downtown => "Downtown",
        NeighbourhoodRegion.VacationIsland => "Vacation Island",
        NeighbourhoodRegion.StudioTown => "Studio Town",
        _ => "Magic Town",
    };
}

public sealed class NeighbourhoodSettings
{
    /// <summary>Full: sidewalks and kerbs across the whole 11-tile strip. Narrow: asphalt only (closer to Maxis' art).</summary>
    public RoadStyle RoadStyle { get; set; } = RoadStyle.Classic;
    /// <summary>Height of the water surface (rivers, lakes).</summary>
    public float WaterLevel { get; set; } = 0;
    /// <summary>Default ground height for a fresh map (above the water).</summary>
    public float BaseHeight { get; set; } = 4;
    /// <summary>Half the width of a tile diamond on the map (lot thumbnails: 4x2 px tiles).</summary>
    public double TileHalfWidthPx { get; set; } = 2.0;
    /// <summary>
    /// Optional colour per terrain material for this map (0..255 RGB, as lit on the map), e.g. Magic Town's dark olive
    /// grass. The shared textures are tinted towards it; materials not listed keep their default look.
    /// </summary>
    public Dictionary<TerrainMaterial, int[]> MaterialColours { get; set; } = new();
    /// <summary>Brightness of the plants on this map: Old Town's painted crowns are dark, the other maps' lighter.</summary>
    public float TreeBrightness { get; set; } = 1;
    /// <summary>Optional strength of a material's pixel grain on this map (1 = default), matched to the map's art.</summary>
    public Dictionary<TerrainMaterial, float> MaterialGrain { get; set; } = new();
    /// <summary>Optional water colour of this map (0..255 RGB, the deep water as drawn), e.g. the 1.0 map's purple river.</summary>
    public int[]? WaterColour { get; set; }
    /// <summary>
    /// Shift (tiles, x and z) of the world under the map. The road grid is fixed to whole 11-tile cells, so a map
    /// whose game roads sit between cells moves the world by this much to put them on the grid.
    /// </summary>
    public float[] ProjectionOffset { get; set; } = [0, 0];
    /// <summary>The street names lots pick from ("%s" is the house number), or null for the game's 11.</summary>
    public List<string>? StreetNames { get; set; }
    /// <summary>Which game map this neighbourhood is (scale, house numbers).</summary>
    public NeighbourhoodRegion Region { get; set; } = NeighbourhoodRegion.OldTown;
}

/// <summary>The editable document: terrain, materials, roads, decorations, lots and the models imported for props.</summary>
public sealed class Neighbourhood
{
    /// <summary>Road cell = a lot's road strip: sidewalk, curb, 7 road tiles, curb, sidewalk.</summary>
    public const int DefaultRoadCell = Lot.RoadStripDepth;
    /// <summary>Tiles between paint samples: one per tile, like the game's grass.</summary>
    public const int MaterialSpacing = 1;
    /// <summary>World size in tiles (54 road cells). Covers the 800x600 map (tile = 4x2 px) with a margin.</summary>
    public const int DefaultWorldTiles = 54 * DefaultRoadCell;
    public const int DefaultHeightSpacing = 2;

    public NeighbourhoodSettings Settings { get; }
    public Heightfield Terrain { get; }
    public SplatMap Materials { get; }
    public RoadNetwork Roads { get; }
    public DecorationLayer Decorations { get; } = new();
    public List<Lot> Lots { get; } = [];
    /// <summary>OBJ models imported into this map, placed as props of their own ids (saved inside the .nhood).</summary>
    public CustomModelLibrary CustomModels { get; } = new();

    /// <summary>The prop type of a prop id: one of this map's imported models, else the built-in catalogue's.</summary>
    public MapPropType? PropType(string? id) => CustomModels.Find(id)?.Type ?? MapPropCatalog.Default.Find(id);

    public int LotsVersion { get; private set; }
    public void MarkLotsChanged() => LotsVersion++;

    public MapProjection Projection { get; private set; }

    public float WorldSize => Terrain.WorldSize;

    public Neighbourhood(NeighbourhoodSettings settings, Heightfield terrain, SplatMap materials, RoadNetwork roads)
    {
        Settings = settings;
        Terrain = terrain;
        Materials = materials;
        Roads = roads;
        Projection = BuildProjection();
    }

    /// <param name="heightSpacing">Tiles between terrain and material samples. The expansion maps draw tiles twice as
    /// big (8 px), so they use 1 to keep shores and material edges crisp on the map.</param>
    public static Neighbourhood CreateFlat(NeighbourhoodSettings? settings = null, int worldTiles = DefaultWorldTiles,
        int heightSpacing = DefaultHeightSpacing)
    {
        settings ??= new NeighbourhoodSettings();
        int cells = (worldTiles + heightSpacing - 1) / heightSpacing;
        var terrain = new Heightfield(cells, heightSpacing, settings.BaseHeight);
        // Paint per tile, as the game keeps a lot's grass: finer than the terrain's heights on the home maps.
        var splat = new SplatMap(cells * heightSpacing / MaterialSpacing + 1, MaterialSpacing);
        int cell = RegionInfo.RoadCellSize(settings.Region);
        var roads = new RoadNetwork((worldTiles + cell - 1) / cell, cell);
        return new Neighbourhood(settings, terrain, splat, roads);
    }

    public void RefreshProjection() => Projection = BuildProjection();

    private MapProjection BuildProjection() =>
        new(new Vector2(WorldSize / 2f + Offset(0), WorldSize / 2f + Offset(1)), Settings.TileHalfWidthPx);

    private float Offset(int axis) => Settings.ProjectionOffset is { Length: 2 } o ? o[axis] : 0;

    public bool IsUnderwater(float x, float z) => Terrain.Sample(x, z) < Settings.WaterLevel;
}
