using System.Text.Json.Serialization;

namespace NeighbourhoodCreator.Core.Model;

/// <summary>Compile-time JSON metadata for the embedded catalogs.</summary>
[JsonSourceGenerationOptions(PropertyNameCaseInsensitive = true)]
[JsonSerializable(typeof(List<MapPropCatalog.PropEntry>), TypeInfoPropertyName = "ListMapPropCatalogEntry")]
[JsonSerializable(typeof(List<PlantCatalog.PlantEntry>), TypeInfoPropertyName = "ListPlantCatalogEntry")]
[JsonSerializable(typeof(List<PlaceableObjectCatalog.LotPlantEntry>), TypeInfoPropertyName = "ListPlaceableObjectCatalogEntry")]
internal sealed partial class CatalogJson : JsonSerializerContext;
