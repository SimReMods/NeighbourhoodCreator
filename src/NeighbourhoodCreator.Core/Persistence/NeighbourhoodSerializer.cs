using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;
using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Core.Persistence;

/// <summary>
/// Editable save format (*.nhood): a zip holding
/// <c>neighbourhood.json</c> (settings, roads, decorations, lots, imported models), <c>heights.f32</c>,
/// <c>materials.u8</c> and each imported model's files as <c>models/&lt;name&gt;/&lt;file&gt;</c> (the OBJ, MTL and
/// textures as imported, under their paths relative to the OBJ).
/// </summary>
public static class NeighbourhoodSerializer
{
    public const int FormatVersion = 1;
    public const string Extension = ".nhood";

    internal sealed record Document(
        int Version,
        NeighbourhoodSettings Settings,
        int TerrainCells,
        float TerrainSpacing,
        int SplatResolution,
        float SplatSpacing,
        int RoadGridSize,
        int RoadCellSize,
        List<int[]> Roads,
        int[]? RoadLinesX,
        int[]? RoadLinesY,
        List<Decoration> Decorations,
        List<Lot> Lots,
        List<ModelEntry> Models);

    /// <summary>An imported model in <c>neighbourhood.json</c>; its files are stored under <c>models/&lt;id name&gt;/</c>.</summary>
    internal sealed record ModelEntry(string Id, string Name, string Obj, float TilesPerUnit, ModelUpAxis Up, List<string> Files);

    private const string ModelsFolder = "models/";

    public static void Save(Neighbourhood nb, string path)
    {
        var doc = new Document(
            FormatVersion, nb.Settings,
            nb.Terrain.Cells, nb.Terrain.Spacing, nb.Materials.Resolution, nb.Materials.Spacing,
            nb.Roads.GridSize, nb.Roads.CellSize,
            nb.Roads.Cells().Select(c => new[] { c.Cx, c.Cy }).ToList(),
            // Only a map whose grid follows the game's lots (RoadNetwork.SetLines) stores its grid lines.
            nb.Roads.IsRegular ? null : [.. nb.Roads.LinesX],
            nb.Roads.IsRegular ? null : [.. nb.Roads.LinesY],
            [.. nb.Decorations.Items],
            nb.Lots,
            nb.CustomModels.Items.Select(m => new ModelEntry(m.Id, m.Name, m.ObjFile, m.TilesPerUnit, m.Up, [.. m.Files.Keys])).ToList());

        string tmp = path + ".tmp";
        using (var fs = File.Create(tmp))
        using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
        {
            using (var s = zip.CreateEntry("neighbourhood.json").Open())
                JsonSerializer.Serialize(s, doc, NhoodJson.Default.Document);
            using (var s = zip.CreateEntry("heights.f32").Open())
                s.Write(System.Runtime.InteropServices.MemoryMarshal.AsBytes(nb.Terrain.Raw));
            using (var s = zip.CreateEntry("materials.u8").Open())
                s.Write(nb.Materials.Raw);
            foreach (var m in nb.CustomModels.Items)
                foreach (var (name, bytes) in m.Files)
                    using (var s = zip.CreateEntry($"{ModelsFolder}{m.FolderName}/{name}").Open())
                        s.Write(bytes);
        }
        File.Move(tmp, path, overwrite: true);
    }

    public static Neighbourhood Load(string path)
    {
        using var file = File.OpenRead(path);
        return Load(file);
    }

    /// <summary>Reads a map from a stream holding a .nhood file (e.g. the shipped Old Town map).</summary>
    public static Neighbourhood Load(Stream stream)
    {
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        Document doc;
        using (var s = Entry(zip, "neighbourhood.json"))
            doc = JsonSerializer.Deserialize(s, NhoodJson.Default.Document) ?? throw new InvalidDataException("Empty neighbourhood document.");
        if (doc.Version > FormatVersion)
            throw new InvalidDataException($"File format version {doc.Version} is newer than supported ({FormatVersion}).");

        var terrain = new Heightfield(doc.TerrainCells, doc.TerrainSpacing);
        var splat = new SplatMap(doc.SplatResolution, doc.SplatSpacing);
        var roads = new RoadNetwork(doc.RoadGridSize, doc.RoadCellSize);
        ReadExact(zip, "heights.f32", System.Runtime.InteropServices.MemoryMarshal.AsBytes(terrain.Raw));
        ReadExact(zip, "materials.u8", splat.Raw);
        if (doc.RoadLinesX is { } xs && doc.RoadLinesY is { } ys) roads.SetLines(xs, ys);
        foreach (var c in doc.Roads) roads.Set(c[0], c[1], true);

        var nb = new Neighbourhood(doc.Settings, terrain, splat, roads);
        nb.Decorations.AddRange(doc.Decorations);
        nb.Lots.AddRange(doc.Lots);
        foreach (var m in doc.Models ?? [])   // a map without imported models may leave the list out
        {
            var files = m.Files.ToDictionary(f => f, f => ReadAll(zip, $"{ModelsFolder}{m.Id[CustomModel.IdPrefix.Length..]}/{f}"), StringComparer.Ordinal);
            nb.CustomModels.Add(new CustomModel(m.Id, m.Name, m.Obj, m.TilesPerUnit, m.Up, files));
        }
        terrain.MarkChanged();
        splat.MarkChanged();
        return nb;
    }

    private static Stream Entry(ZipArchive zip, string name) =>
        (zip.GetEntry(name) ?? throw new InvalidDataException($"Missing '{name}' in neighbourhood file.")).Open();

    private static byte[] ReadAll(ZipArchive zip, string name)
    {
        using var s = Entry(zip, name);
        using var copy = new MemoryStream();
        s.CopyTo(copy);
        return copy.ToArray();
    }

    private static void ReadExact(ZipArchive zip, string name, Span<byte> target)
    {
        using var s = Entry(zip, name);
        int read = 0;
        while (read < target.Length)
        {
            int n = s.Read(target[read..]);
            if (n == 0) throw new InvalidDataException($"'{name}' is truncated.");
            read += n;
        }
    }
}

/// <summary>Compile-time JSON metadata for <c>neighbourhood.json</c> (indented, enums as names).</summary>
[JsonSourceGenerationOptions(WriteIndented = true, UseStringEnumConverter = true)]
[JsonSerializable(typeof(NeighbourhoodSerializer.Document))]
internal sealed partial class NhoodJson : JsonSerializerContext;
