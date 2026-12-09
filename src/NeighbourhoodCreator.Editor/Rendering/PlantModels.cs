using System.Reflection;
using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Editor.Rendering;

/// <summary>
/// The 3D models of the Seasonal Plants (one .ncpm per plant GUID, embedded in the app). Each model is a vertex-coloured triangle list in tiles, standing on its footprint
/// centre, with the art's lighting baked in from straight above.
/// </summary>
public static class PlantModels
{
    private const string Prefix = "PlantModels/";
    private static readonly Dictionary<(uint, PlantLook), float[]?> Cache = new();

    private static string Name(uint guid, PlantLook look) =>
        look == PlantLook.Summer ? $"0x{guid:X8}" : $"0x{guid:X8}_{look.ToString().ToLowerInvariant()}";

    /// <summary>Models that exist: every plant's summer look, plus the winter/autumn looks some have.</summary>
    public static IReadOnlySet<string> Available { get; } = Assembly.GetExecutingAssembly().GetManifestResourceNames()
        .Where(n => n.StartsWith(Prefix, StringComparison.Ordinal))
        .Select(n => Path.GetFileNameWithoutExtension(n[Prefix.Length..]).ToUpperInvariant())
        .ToHashSet();

    /// <summary>The look actually available: the requested one, else summer, else none.</summary>
    public static PlantLook? Resolve(uint guid, PlantLook look) =>
        Available.Contains(Name(guid, look).ToUpperInvariant()) ? look
        : Available.Contains(Name(guid, PlantLook.Summer).ToUpperInvariant()) ? PlantLook.Summer : null;

    /// <summary>Interleaved pos3, normal3, colour3 vertices (the decoration mesh layout), or null when there is no model.</summary>
    public static float[]? Load(uint guid, PlantLook look = PlantLook.Summer)
    {
        if (Cache.TryGetValue((guid, look), out var cached)) return cached;
        float[]? mesh = null;
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream($"{Prefix}{Name(guid, look)}.ncpm");
        if (stream is not null) mesh = Read(stream);
        Cache[(guid, look)] = mesh;
        return mesh;
    }

    /// <summary>Parses an .ncpm model (<see cref="NcpmReader"/>).</summary>
    public static float[] Read(Stream compressed) => NcpmReader.Read(compressed);
}
