using System.Reflection;
using System.Runtime.CompilerServices;
using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Editor.Rendering;

/// <summary>
/// The map prop models: the built-in ones (one MapProps/&lt;id&gt;.ncpm per prop, embedded in the
/// app), the OBJ props next to the app, and the OBJ models imported into the map. Triangle lists in tiles, standing on
/// their footprint centre, vertex-coloured and (most of them) partly textured. Their colours are albedo; the renderer
/// lights them.
/// </summary>
public static class MapPropModels
{
    private const string Prefix = "MapProps/";
    private static readonly Dictionary<string, (float Bottom, float Top)> HeightCache = new();
    private static readonly Dictionary<string, List<ModelPart>?> PartsCache = new();
    // Imported models are cached with the model itself, so they go when no map or undo step holds them any more.
    private static readonly ConditionalWeakTable<CustomModel, List<ModelPart>?> CustomCache = new();

    /// <summary>
    /// A prop's model as parts: an imported model's OBJ, the OBJ the catalogue names (textured, per material), or
    /// the embedded .ncpm as a coloured part and a textured one. Null when the prop has no model.
    /// </summary>
    public static IReadOnlyList<ModelPart>? Parts(MapPropType type)
    {
        if (type.Custom is { } custom) return CustomCache.GetValue(custom, m => NonEmpty(TryRead(m)));
        if (PartsCache.TryGetValue(type.Id, out var cached)) return cached;
        List<ModelPart>? parts = null;
        if (type.ModelPath is { } obj && File.Exists(obj))
            parts = ObjReader.Read(obj);
        else if (Load(type.Id) is { } model)
        {
            parts = [new ModelPart(model.Coloured, null)];
            if (model.TexturePng is { } png)
                parts.Add(new ModelPart(model.Textured, new ModelTexture($"{Prefix}{type.Id}", () => new MemoryStream(png))));
        }
        return PartsCache[type.Id] = NonEmpty(parts);
    }

    /// <summary>
    /// An imported model's parts, or null when its OBJ cannot be drawn (the import dialog checks this first, so only
    /// a hand-edited map file gets here; such a model is left out rather than stopping the editor).
    /// </summary>
    private static List<ModelPart>? TryRead(CustomModel model)
    {
        try
        {
            return ObjReader.Read(model);
        }
        catch (Exception e) when (e is FormatException or InvalidDataException or ArgumentException)
        {
            Console.Error.WriteLine($"Model {model.Id}: {e.Message}");
            return null;
        }
    }

    private static List<ModelPart>? NonEmpty(List<ModelPart>? parts)
    {
        parts?.RemoveAll(p => p.Vertices.Length == 0);
        return parts is { Count: > 0 } ? parts : null;
    }

    /// <summary>Lowest and highest point of a prop's model (tiles, at scale 1), for its selection box.</summary>
    public static (float Bottom, float Top) Heights(MapPropType type)
    {
        if (type.Custom is { } custom) return (0, custom.Size.Y);
        if (HeightCache.TryGetValue(type.Id, out var h)) return h;
        float lo = 0, hi = 1;
        if (Parts(type) is { } parts && parts.Sum(p => p.Vertices.Length) >= 9)
        {
            var v = parts.SelectMany(p => p.Vertices).ToArray();
            lo = float.MaxValue;
            hi = float.MinValue;
            for (int i = 1; i < v.Length; i += 9)
            {
                lo = MathF.Min(lo, v[i]);
                hi = MathF.Max(hi, v[i]);
            }
        }
        return HeightCache[type.Id] = (lo, hi);
    }

    private static NcpmModel? Load(string id)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream($"{Prefix}{id}.ncpm");
        return stream is null ? null : NcpmReader.ReadModel(stream);
    }
}
