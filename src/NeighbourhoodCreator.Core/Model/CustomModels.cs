using System.Numerics;
using System.Text;

namespace NeighbourhoodCreator.Core.Model;

/// <summary>Which OBJ axis points up: Y (Blender's OBJ export, most tools) or Z (CAD, the built-in OBJ props).</summary>
public enum ModelUpAxis { Y, Z }

/// <summary>
/// An OBJ model imported into the map, carried in the .nhood file so a shared map brings its models along.
/// <see cref="Files"/> holds the raw files as imported (the OBJ, its MTL and textures), keyed by their path relative
/// to the OBJ's folder. The model is placed as a map prop of id <see cref="Id"/> ("custom/&lt;name&gt;"):
/// <see cref="TilesPerUnit"/> and <see cref="Up"/> turn its coordinates into tiles, and it is moved so it stands
/// centred on the placement point with its lowest point on the ground. Immutable: a different scale is a new import.
/// </summary>
public sealed class CustomModel
{
    public const string IdPrefix = "custom/";
    public const string Group = "Custom";

    public string Id { get; }
    public string Name { get; }
    /// <summary>Key of the OBJ file in <see cref="Files"/>.</summary>
    public string ObjFile { get; }
    public float TilesPerUnit { get; }
    public ModelUpAxis Up { get; }
    public IReadOnlyDictionary<string, byte[]> Files { get; }
    /// <summary>The model's size in tiles (x, height, z) after scaling.</summary>
    public Vector3 Size { get; }
    /// <summary>The catalogue entry it is placed with (footprint from the scaled bounds, group "Custom").</summary>
    public MapPropType Type { get; }

    // Added after scaling and turning upright: centres the model on the placement point and stands it on the ground.
    private readonly Vector3 _offset;

    /// <exception cref="InvalidDataException">The OBJ is missing from <paramref name="files"/> or has no geometry.</exception>
    public CustomModel(string id, string name, string objFile, float tilesPerUnit, ModelUpAxis up, IReadOnlyDictionary<string, byte[]> files)
    {
        if (!id.StartsWith(IdPrefix, StringComparison.Ordinal)) throw new ArgumentException($"Custom model ids start with '{IdPrefix}'.", nameof(id));
        if (!(tilesPerUnit > 0)) throw new ArgumentOutOfRangeException(nameof(tilesPerUnit));
        if (!files.TryGetValue(objFile, out var obj)) throw new InvalidDataException($"'{objFile}' is missing from model '{name}'.");
        (Id, Name, ObjFile, TilesPerUnit, Up, Files) = (id, name, objFile, tilesPerUnit, up, files);
        var (min, max) = Upright(ObjGeometry.Bounds(obj), tilesPerUnit, up);
        Size = max - min;
        _offset = new Vector3(-(min.X + max.X) / 2, -min.Y, -(min.Z + max.Z) / 2);
        Type = new MapPropType(id, name, null, Footprint(Size.X), Footprint(Size.Z), 1f, Group, Custom: this);
    }

    /// <summary>The folder name of the model inside the .nhood file (its id without the prefix).</summary>
    public string FolderName => Id[IdPrefix.Length..];

    /// <summary>A point of the OBJ in the editor's space (Y-up tiles, standing on the origin).</summary>
    public Vector3 ToEditor(Vector3 obj) => Turn(obj, Up) * TilesPerUnit + _offset;

    /// <summary>A direction (normal) of the OBJ in the editor's space.</summary>
    public Vector3 ToEditorDirection(Vector3 obj) => Turn(obj, Up);

    /// <summary>
    /// The file an OBJ or MTL names (<c>mtllib</c>, <c>map_Kd</c>): by its relative path, else by its file name
    /// alone (exporters often write absolute paths of the machine the model was made on). Null when not imported.
    /// </summary>
    public byte[]? File(string reference)
    {
        string key = ObjFileSet.Normalise(reference);
        if (Files.TryGetValue(key, out var bytes)) return bytes;
        string name = ObjFileSet.FileName(reference);
        return Files.FirstOrDefault(kv => string.Equals(ObjFileSet.FileName(kv.Key), name, StringComparison.OrdinalIgnoreCase)).Value;
    }

    /// <summary>The bounds (editor axes, tiles) of an OBJ's raw <paramref name="bounds"/> at that scale and up axis.</summary>
    public static (Vector3 Min, Vector3 Max) Upright((Vector3 Min, Vector3 Max) bounds, float tilesPerUnit, ModelUpAxis up)
    {
        var a = Turn(bounds.Min, up) * tilesPerUnit;
        var b = Turn(bounds.Max, up) * tilesPerUnit;
        return (Vector3.Min(a, b), Vector3.Max(a, b));
    }

    /// <summary>OBJ axes to the editor's Y-up axes: Z-up (x, y, z) becomes (x, z, -y), a rotation that keeps the winding.</summary>
    private static Vector3 Turn(Vector3 v, ModelUpAxis up) => up == ModelUpAxis.Z ? new Vector3(v.X, v.Z, -v.Y) : v;

    private static int Footprint(float size) => Math.Max(1, (int)MathF.Ceiling(size - 1e-3f));
}

/// <summary>The models imported into a map. Changes bump <see cref="Version"/>; undo snapshots copy the list.</summary>
public sealed class CustomModelLibrary
{
    private readonly List<CustomModel> _items = [];
    public IReadOnlyList<CustomModel> Items => _items;
    public int Version { get; private set; }

    public CustomModel? Find(string? id) => id is null ? null : _items.FirstOrDefault(m => m.Id == id);

    public void Add(CustomModel model)
    {
        if (Find(model.Id) is not null) throw new ArgumentException($"A model with id '{model.Id}' is already imported.", nameof(model));
        _items.Add(model);
        Version++;
    }

    public bool Remove(string id)
    {
        bool removed = _items.RemoveAll(m => m.Id == id) > 0;
        if (removed) Version++;
        return removed;
    }

    /// <summary>A free id for a model called <paramref name="name"/>: "custom/" plus the name in lower case, letters,
    /// digits and '-', other characters as '_', numbered when taken ("custom/house_2").</summary>
    public string UniqueId(string name)
    {
        var sb = new StringBuilder();
        foreach (char ch in name.Trim().ToLowerInvariant())
            if (ch is >= 'a' and <= 'z' or >= '0' and <= '9' or '-') sb.Append(ch);
            else if (sb.Length > 0 && sb[^1] != '_') sb.Append('_');   // runs of anything else become one '_'

        string stem = sb.ToString().Trim('_');
        if (stem.Length == 0) stem = "model";
        string id = CustomModel.IdPrefix + stem;
        for (int n = 2; Find(id) is not null; n++) id = $"{CustomModel.IdPrefix}{stem}_{n}";
        return id;
    }

    public CustomModel[] Snapshot() => [.. _items];

    public void Restore(IEnumerable<CustomModel> items)
    {
        _items.Clear();
        _items.AddRange(items);
        Version++;
    }
}

/// <summary>The few facts of an OBJ the model needs without drawing it.</summary>
public static class ObjGeometry
{
    /// <summary>The OBJ's text lines.</summary>
    public static IEnumerable<string> Lines(byte[] file)
    {
        using var reader = new StringReader(Encoding.UTF8.GetString(file));
        while (reader.ReadLine() is { } line) yield return line;
    }

    /// <summary>
    /// The smallest box holding the OBJ's vertices (its own axes and units).
    /// </summary>
    /// <exception cref="InvalidDataException">A vertex line does not parse, or there are no vertices or faces.</exception>
    public static (Vector3 Min, Vector3 Max) Bounds(byte[] obj)
    {
        Vector3 min = new(float.MaxValue), max = new(float.MinValue);
        int vertices = 0, faces = 0, number = 0;
        foreach (var line in Lines(obj))
        {
            number++;
            var f = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (f.Length == 0) continue;
            if (f[0] == "f") faces++;
            if (f[0] != "v") continue;
            if (f.Length < 4 || !TryFloat(f[1], out float x) || !TryFloat(f[2], out float y) || !TryFloat(f[3], out float z))
                throw new InvalidDataException($"Line {number}: not a vertex ('{line.Trim()}').");
            var p = new Vector3(x, y, z);
            min = Vector3.Min(min, p);
            max = Vector3.Max(max, p);
            vertices++;
        }
        if (vertices < 3 || faces == 0) throw new InvalidDataException("The OBJ has no faces.");
        return (min, max);
    }

    public static bool TryFloat(string s, out float value) =>
        float.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out value) &&
        float.IsFinite(value);
}
