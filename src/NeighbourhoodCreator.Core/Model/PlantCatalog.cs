using System.Text.Json;
using System.Text.Json.Serialization;

namespace NeighbourhoodCreator.Core.Model;

public enum PlantCategory { Tree, Shrub, Flower }

/// <summary>A real game plant object (from the Seasonal Plants set) that can stand on the map and inside lots.</summary>
public sealed record PlantType(uint Guid, string Name, string File, DecorationKind Shape, PlantCategory Category)
{
    /// <summary>Which game or expansion the object ships with, from its file path.</summary>
    public string Source => File.Split('/')[0] switch
    {
        "GameData" => "The Sims",
        "ExpansionPack" => "Livin' Large",
        "ExpansionPack2" => "House Party",
        "ExpansionPack3" => "Hot Date",
        "ExpansionPack4" => "Vacation",
        "ExpansionPack5" => "Unleashed",
        "ExpansionPack6" => "Superstar",
        "ExpansionPack7" => "Makin' Magic",
        "ExpansionShared" => "Expansions",
        "Downloads" => "Download",
        var other => other,
    };

    /// <summary>Whether the object can be placed inside lots (see <see cref="PlaceableObjectCatalog"/>).</summary>
    public bool FitsOnLots => PlaceableObjectCatalog.Contains(Guid);

    /// <summary>Name without the catalog prefix ("Trees - Pine" → "Pine").</summary>
    public string ShortName
    {
        get
        {
            var parts = Name.Split(" - ");
            return parts.Length > 1 && parts[0] is "Trees" or "Tree" or "Shrub" or "Flowers" or "Topiaries" or "Plant"
                ? string.Join(" - ", parts.Skip(parts[0] is "Flowers" or "Plant" ? 2 : 1).DefaultIfEmpty(parts[^1]))
                : Name;
        }
    }
}

/// <summary>
/// The plants the editor offers. Built from the embedded Plants.json.
/// </summary>
public sealed class PlantCatalog
{
    public IReadOnlyList<PlantType> Plants { get; }
    private readonly Dictionary<uint, PlantType> _byGuid;

    public PlantCatalog(IEnumerable<PlantType> plants)
    {
        Plants = plants.ToList();
        _byGuid = Plants.GroupBy(p => p.Guid).ToDictionary(g => g.Key, g => g.First());
    }

    public PlantType? Find(uint guid) => _byGuid.GetValueOrDefault(guid);

    public IEnumerable<PlantType> In(PlantCategory category) => Plants.Where(p => p.Category == category);

    public static PlantCatalog Default { get; } = LoadEmbedded();

    // Plants the demo and the generic brushes use.
    public const uint Pine = 0x39319021, Birch = 0x1468C3A7, Mulberry = 0x09D8DCEC, LowRoundShrub = 0x2C555EA3, WildFlowers = 0x96E3398D,
        Poplar = 0xC99AC74E, BeverlyCypress = 0x9DA7B210, CurbTree = 0x1671A218,
        Fir = 0x8BA56284, Spruce = 0x51474702;

    internal sealed record PlantEntry(string Guid, string Name, string File, string Shape, string Category);

    private static PlantCatalog LoadEmbedded()
    {
        using var s = typeof(PlantCatalog).Assembly.GetManifestResourceStream("NeighbourhoodCreator.Core.Plants.json")
                      ?? throw new InvalidOperationException("Plants.json resource missing");
        var entries = JsonSerializer.Deserialize(s, CatalogJson.Default.ListPlantCatalogEntry) ?? [];
        return new PlantCatalog(entries.Select(e => new PlantType(
            Convert.ToUInt32(e.Guid, 16), e.Name, e.File, Enum.Parse<DecorationKind>(e.Shape), Enum.Parse<PlantCategory>(e.Category))));
    }
}
