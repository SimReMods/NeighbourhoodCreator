using System.Text.Json;

namespace NeighbourhoodCreator.Core.Model;

/// <summary>
/// A game plant that can stand inside a lot: its catalog GUID and name, and the tiles it covers. The plant's position
/// is the tile of its master part; <see cref="Footprint"/> lists the covered tiles relative to it when facing
/// direction 0 (just (0, 0) for a single-tile object).
/// </summary>
public sealed record PlaceableObject(uint Guid, string Name, IReadOnlyList<(int X, int Y)> Footprint)
{
    public bool IsMultiTile => Footprint.Count > 1;

    /// <summary>The covered tiles relative to the master's tile when facing <paramref name="direction"/> (0/2/4/6),
    /// turned the way the game turns a multi-tile object.</summary>
    public IEnumerable<(int X, int Y)> Tiles(int direction) => Footprint.Select(t => Turn(t.X, t.Y, direction));

    /// <summary>A tile offset turned by a direction: 0 = as designed, 2/4/6 = a quarter, half and three-quarter turn.</summary>
    public static (int X, int Y) Turn(int dx, int dy, int direction) => (direction & 7) switch
    {
        0 => (dx, dy),
        2 => (-dy, dx),
        4 => (-dx, -dy),
        6 => (dy, -dx),
        _ => throw new ArgumentOutOfRangeException(nameof(direction), $"direction {direction} must be 0, 2, 4 or 6"),
    };
}

/// <summary>
/// The plants that can be placed inside lots (trees, shrubs, flowers; single-tile objects and multi-tile trees), with
/// their footprints. Built from the embedded LotPlants.json.
/// </summary>
public static class PlaceableObjectCatalog
{
    private static readonly Lazy<IReadOnlyList<PlaceableObject>> LazyAll = new(Load);

    private static readonly Lazy<Dictionary<uint, PlaceableObject>> LazyByGuid = new(() => All.ToDictionary(o => o.Guid));

    public static IReadOnlyList<PlaceableObject> All => LazyAll.Value;

    public static bool Contains(uint guid) => LazyByGuid.Value.ContainsKey(guid);

    public static PlaceableObject? Find(uint guid) => LazyByGuid.Value.GetValueOrDefault(guid);

    internal sealed record LotPlantEntry(string Guid, string Name, int[][] Footprint);

    private static IReadOnlyList<PlaceableObject> Load()
    {
        using var s = typeof(PlaceableObjectCatalog).Assembly.GetManifestResourceStream("NeighbourhoodCreator.Core.LotPlants.json")
                      ?? throw new InvalidOperationException("LotPlants.json resource missing");
        var entries = JsonSerializer.Deserialize(s, CatalogJson.Default.ListPlaceableObjectCatalogEntry) ?? [];
        return [.. entries.Select(e => new PlaceableObject(Convert.ToUInt32(e.Guid, 16), e.Name,
            [.. e.Footprint.Select(t => (t[0], t[1]))])).OrderBy(o => o.Name, StringComparer.Ordinal)];
    }
}
