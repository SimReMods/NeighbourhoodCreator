using System.Text.Json;

namespace NeighbourhoodCreator.Core.Model;

/// <summary>
/// One map prop: a recreation of an object painted into a game neighbourhood picture (a water tower, a sound stage,
/// the ferry), or an imported textured model. Its footprint is its ground size in tiles along X and Z at rotation 0;
/// <paramref name="DefaultScale"/> is the scale it is placed at. <paramref name="Region"/> is the game map it comes
/// from (null for imported art); <paramref name="GroupName"/> heads it in the catalogue; <paramref name="ModelPath"/>
/// is its OBJ file for textured props (null: an embedded .ncpm model named by the id); <paramref name="Custom"/> is
/// the model imported into the map for its custom props (see <see cref="Neighbourhood.PropType"/>).
/// </summary>
public sealed record MapPropType(string Id, string Name, NeighbourhoodRegion? Region, int FootprintX, int FootprintZ, float DefaultScale,
    string? GroupName = null, string? ModelPath = null, CustomModel? Custom = null)
{
    public string Group => GroupName ?? (Region is { } r ? RegionInfo.DisplayName(r) : "Other");
}

/// <summary>
/// The map props the editor can place, from the embedded MapProps.json. Each entry matches a built-in model
/// (App/Assets/MapProps/&lt;id&gt;.ncpm): its name, footprint and the region it belongs to.
/// </summary>
public sealed class MapPropCatalog
{
    private readonly Dictionary<string, MapPropType> _byId;

    public IReadOnlyList<MapPropType> Props { get; }

    public MapPropCatalog(IEnumerable<MapPropType> props)
    {
        Props = [.. props];
        _byId = Props.ToDictionary(p => p.Id, StringComparer.Ordinal);
    }

    public MapPropType? Find(string? id) => id is not null ? _byId.GetValueOrDefault(id) : null;

    public IEnumerable<MapPropType> In(NeighbourhoodRegion region) => Props.Where(p => p.Region == region);

    /// <summary>The built-in props plus the OBJ props found next to the app (Assets/ObjProps).</summary>
    public static MapPropCatalog Default { get; } = new(LoadEmbedded().Props.Concat(
        ObjPropScanner.Scan(Path.Combine(AppContext.BaseDirectory, "Assets", "ObjProps"))));

    internal sealed record PropEntry(string Id, string Name, string Region, int[] Footprint, float Scale);

    private static MapPropCatalog LoadEmbedded()
    {
        using var s = typeof(MapPropCatalog).Assembly.GetManifestResourceStream("NeighbourhoodCreator.Core.MapProps.json")
                      ?? throw new InvalidOperationException("MapProps.json resource missing");
        var entries = JsonSerializer.Deserialize(s, CatalogJson.Default.ListMapPropCatalogEntry) ?? [];
        return new MapPropCatalog(entries.Select(e => new MapPropType(
            e.Id, e.Name, Enum.Parse<NeighbourhoodRegion>(e.Region), e.Footprint[0], e.Footprint[1], e.Scale)));
    }
}
