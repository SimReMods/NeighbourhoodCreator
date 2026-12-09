using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Core.Editing;

/// <summary>
/// The world tiles a plant covers inside a lot. A plant decoration on a lot stands at the centre of its footprint; the
/// game object's master part (its position in the game) is on one of those tiles. Game offsets map to the world as
/// game +x = world +Z, game +y = world -X (see Lots.GameLotMapping.WorldToTile).
/// </summary>
public static class PlantFootprint
{
    /// <summary>Quarter turns (0..3) of a decoration's rotation; the game direction is twice that.</summary>
    public static int Quarter(float rotation) => ((int)MathF.Round(rotation / (MathF.PI / 2)) % 4 + 4) % 4;

    /// <summary>The covered tiles relative to the master's tile, in world (x, z) tile steps.</summary>
    public static IReadOnlyList<(int X, int Z)> WorldOffsets(uint plant, int quarter) =>
        PlaceableObjectCatalog.Find(plant) is { } o
            ? [.. o.Tiles(quarter * 2).Select(t => (-t.Y, t.X))]
            : [(0, 0)];

    /// <summary>From the master tile's centre to the footprint's centre, in world units.</summary>
    public static (float X, float Z) CentreOffset(uint plant, int quarter)
    {
        var offsets = WorldOffsets(plant, quarter);
        return ((float)offsets.Average(t => t.X), (float)offsets.Average(t => t.Z));
    }

    /// <summary>The master tile (world tile indices) of a plant standing with its footprint centred on (x, z).</summary>
    public static (int X, int Z) MasterTile(uint plant, int quarter, float x, float z)
    {
        var (ox, oz) = CentreOffset(plant, quarter);
        return ((int)MathF.Floor(x - ox), (int)MathF.Floor(z - oz));
    }

    /// <summary>Snaps a point to where the footprint lines up with tiles: the centre for the master tile under it.</summary>
    public static (float X, float Z) Snap(uint plant, int quarter, float x, float z)
    {
        var (ox, oz) = CentreOffset(plant, quarter);
        var (mx, mz) = MasterTile(plant, quarter, x, z);
        return (mx + 0.5f + ox, mz + 0.5f + oz);
    }

    /// <summary>The world tiles covered by a plant whose footprint is centred on (x, z).</summary>
    public static IEnumerable<(int X, int Z)> Tiles(uint plant, int quarter, float x, float z)
    {
        var (mx, mz) = MasterTile(plant, quarter, x, z);
        return WorldOffsets(plant, quarter).Select(t => (mx + t.X, mz + t.Z));
    }

    public static IEnumerable<(int X, int Z)> Tiles(Decoration d) => Tiles(d.Plant, Quarter(d.Rotation), d.X, d.Z);
}
