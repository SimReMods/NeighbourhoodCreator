using System.Numerics;

namespace NeighbourhoodCreator.Core.Model;

/// <summary>
/// An OBJ read from disk for importing into a map: the OBJ, the MTL files it names (<c>mtllib</c>) and the textures
/// they name (<c>map_Kd</c>, any format the editor reads: PNG, JPG…), as raw bytes keyed by their path relative to
/// the OBJ's folder. References are looked for relative to the file naming them, then the OBJ's folder, then by
/// file name alone in the OBJ's folder; files not found are listed in <see cref="Missing"/>.
/// </summary>
public sealed class ObjFileSet
{
    /// <summary>The OBJ's file name without its extension.</summary>
    public string Name { get; }
    public string ObjFile { get; }
    public IReadOnlyDictionary<string, byte[]> Files { get; }
    public IReadOnlyList<string> Missing { get; }
    /// <summary>The vertices' bounds in the OBJ's own axes and units.</summary>
    public (Vector3 Min, Vector3 Max) Bounds { get; }

    private ObjFileSet(string name, string objFile, Dictionary<string, byte[]> files, List<string> missing)
    {
        (Name, ObjFile, Files, Missing) = (name, objFile, files, missing);
        Bounds = ObjGeometry.Bounds(files[objFile]);
    }

    /// <exception cref="InvalidDataException">The OBJ has no geometry or a vertex does not parse.</exception>
    public static ObjFileSet Read(string objPath)
    {
        string root = Path.GetDirectoryName(Path.GetFullPath(objPath))!;
        var files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        var missing = new List<string>();
        string objKey = Path.GetFileName(objPath);
        files[objKey] = File.ReadAllBytes(objPath);

        foreach (var line in ObjGeometry.Lines(files[objKey]))
        {
            var f = Fields(line);
            if (f.Length < 2 || f[0] != "mtllib") continue;
            foreach (var mtl in MaterialLibraries(f, r => Store(r, root, root, files), missing))
                foreach (var mtlLine in ObjGeometry.Lines(File.ReadAllBytes(mtl)))
                    if (TextureReference(Fields(mtlLine)) is { } tex && Store(tex, Path.GetDirectoryName(mtl)!, root, files) is null)
                        Note(missing, tex);
        }
        return new ObjFileSet(Path.GetFileNameWithoutExtension(objPath), objKey, files, missing);
    }

    /// <summary>The model at that scale and up axis.</summary>
    public CustomModel ToModel(string id, string name, float tilesPerUnit, ModelUpAxis up) =>
        new(id, name, ObjFile, tilesPerUnit, up, Files);

    /// <summary>The model's size in tiles (x, height, z) at that scale and up axis.</summary>
    public Vector3 Size(float tilesPerUnit, ModelUpAxis up)
    {
        var (min, max) = CustomModel.Upright(Bounds, tilesPerUnit, up);
        return max - min;
    }

    /// <summary>A line's whitespace-separated fields.</summary>
    public static string[] Fields(string line) => line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    /// <summary>
    /// The files an <c>mtllib</c> line names, as <paramref name="resolve"/> finds them: the whole rest of the line
    /// when that is one name with spaces, else each field (the line may list several). Names not found go to
    /// <paramref name="missing"/>.
    /// </summary>
    public static List<string> MaterialLibraries(string[] fields, Func<string, string?> resolve, List<string> missing)
    {
        if (resolve(string.Join(' ', fields[1..])) is { } whole) return [whole];
        var found = new List<string>();
        foreach (var name in fields.Length > 2 ? fields[1..] : [fields[1]])
            if (resolve(name) is { } one) found.Add(one);
            else Note(missing, name);
        return found;
    }

    /// <summary>The image a <c>map_Kd</c> line names (options such as <c>-s 1 1 1</c> skipped), or null.</summary>
    public static string? TextureReference(string[] fields)
    {
        if (fields.Length < 2 || fields[0] != "map_Kd") return null;
        return fields[1].StartsWith('-') ? fields[^1] : string.Join(' ', fields[1..]);
    }

    /// <summary>A reference as a key: forward slashes, no leading "./".</summary>
    public static string Normalise(string reference)
    {
        string s = reference.Trim().Replace('\\', '/');
        while (s.StartsWith("./", StringComparison.Ordinal)) s = s[2..];
        return s;
    }

    /// <summary>The file name a reference ends in (either kind of slash).</summary>
    public static string FileName(string reference) => Normalise(reference).Split('/')[^1];

    /// <summary>Finds a referenced file on disk and stores it under its key; returns its path, or null.</summary>
    private static string? Store(string reference, string from, string root, Dictionary<string, byte[]> files)
    {
        if (Candidates(Normalise(reference), from, root).FirstOrDefault(File.Exists) is not { } found) return null;
        string full = Path.GetFullPath(found);
        string rel = Path.GetRelativePath(root, full).Replace('\\', '/');
        string key = rel.StartsWith("../", StringComparison.Ordinal) || Path.IsPathRooted(rel) ? Path.GetFileName(full) : rel;
        files.TryAdd(key, File.ReadAllBytes(full));
        return full;
    }

    private static void Note(List<string> missing, string reference)
    {
        string name = Normalise(reference);
        if (!missing.Contains(name)) missing.Add(name);
    }

    private static IEnumerable<string> Candidates(string reference, string from, string root)
    {
        if (Path.IsPathRooted(reference))
        {
            yield return Path.Combine(root, FileName(reference));
            yield return reference;
            yield break;
        }
        yield return Path.Combine(from, reference);
        yield return Path.Combine(root, reference);
        yield return Path.Combine(root, FileName(reference));
    }
}
