using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Editor.Rendering;

/// <summary>One material's triangles of a model: interleaved pos3, normal3, and uv (u, v, 0) when
/// <paramref name="Texture"/> is set, else the material's colour (r, g, b): the decoration mesh layout.</summary>
public sealed record ModelPart(float[] Vertices, ModelTexture? Texture);

/// <summary>A model's texture image (PNG or JPG): <paramref name="Key"/> names it once for the texture cache.</summary>
public sealed record ModelTexture(string Key, Func<Stream> Open)
{
    public static ModelTexture FromFile(string path) => new(path, () => File.OpenRead(path));
}

/// <summary>
/// Reads plain OBJ + MTL models (positions, texture coordinates, normals, polygons, usemtl; map_Kd and Kd from the
/// MTL): the textured props found next to the app, and the models imported into a map. The editor is Y-up; each
/// source says how its coordinates turn into the editor's. Texture v is flipped for GL (images are uploaded top row
/// first). Faces naming vertices that do not exist are skipped.
/// </summary>
public static class ObjReader
{
    private sealed record Material(Vector3 Kd, ModelTexture? Texture);

    /// <summary>
    /// Where a model's files come from: the MTL text of an <c>mtllib</c> name, the texture of a <c>map_Kd</c> name
    /// (given the folder, relative to the OBJ, of the MTL naming it), and the turn from OBJ to editor coordinates.
    /// </summary>
    private sealed record Source(
        Func<string, IEnumerable<string>?> Mtl,
        Func<string, string, ModelTexture?> Texture,
        Func<Vector3, Vector3> Position,
        Func<Vector3, Vector3> Direction);

    /// <summary>A textured prop of the app's Assets/ObjProps: Z-up in tiles, its files beside it.</summary>
    public static List<ModelPart> Read(string path)
    {
        string dir = Path.GetDirectoryName(path)!;
        static Vector3 ZUp(Vector3 v) => new(v.X, v.Z, -v.Y);
        string? OnDisk(string folder, string name) =>
            new[] { Path.Combine(dir, folder, name), Path.Combine(dir, name) }.FirstOrDefault(File.Exists);
        return Read(File.ReadLines(path), new Source(
            name => OnDisk(dir, name) is { } mtl ? File.ReadLines(mtl) : null,
            (folder, name) => OnDisk(folder, name) is { } tex ? ModelTexture.FromFile(tex) : null,
            ZUp, ZUp));
    }

    /// <summary>A model imported into the map, from its embedded files, scaled and stood up as it was imported.</summary>
    public static List<ModelPart> Read(CustomModel model) =>
        Read(ObjGeometry.Lines(model.Files[model.ObjFile]), new Source(
            name => model.File(name) is { } mtl ? ObjGeometry.Lines(mtl) : null,
            (folder, name) => model.File(Path.Combine(folder, name)) is { } tex ? new ModelTexture("custom:" + Convert.ToHexString(SHA1.HashData(tex)), () => new MemoryStream(tex)) : null,
            model.ToEditor, model.ToEditorDirection));

    private static List<ModelPart> Read(IEnumerable<string> lines, Source source)
    {
        var pos = new List<Vector3>();
        var uv = new List<Vector2>();
        var nrm = new List<Vector3>();
        var materials = new Dictionary<string, Material>();
        var byMaterial = new Dictionary<string, List<float>>();
        string current = "";
        foreach (var raw in lines)
        {
            var f = ObjFileSet.Fields(raw);
            if (f.Length == 0) continue;
            switch (f[0])
            {
                case "v" when f.Length >= 4: pos.Add(source.Position(new Vector3(F(f[1]), F(f[2]), F(f[3])))); break;
                case "vt" when f.Length >= 2: uv.Add(new Vector2(F(f[1]), f.Length > 2 ? F(f[2]) : 0)); break;
                case "vn" when f.Length >= 4: nrm.Add(SafeNormal(source.Direction(new Vector3(F(f[1]), F(f[2]), F(f[3]))))); break;
                case "mtllib" when f.Length >= 2:
                    foreach (var name in ObjFileSet.MaterialLibraries(f, n => source.Mtl(n) is not null ? n : null, []))
                        ReadMtl(source.Mtl(name)!, Folder(name), source, materials);
                    break;
                case "usemtl": current = string.Join(' ', f[1..]); break;
                case "f":
                    if (!byMaterial.TryGetValue(current, out var list)) byMaterial[current] = list = [];
                    var corners = f[1..].Select(c => Corner(c, pos.Count, uv.Count, nrm.Count)).ToArray();
                    if (corners.Any(c => c.V < 0 || c.V >= pos.Count)) break;
                    for (int k = 1; k + 1 < corners.Length; k++)
                        Triangle(list, materials.GetValueOrDefault(current), pos, uv, nrm, corners[0], corners[k], corners[k + 1]);
                    break;
            }
        }
        return byMaterial.Where(kv => kv.Value.Count > 0)
            .Select(kv => new ModelPart([.. kv.Value], materials.GetValueOrDefault(kv.Key)?.Texture))
            .ToList();
    }

    /// <summary>The folder part of a relative file name ("" for none).</summary>
    private static string Folder(string name) => Path.GetDirectoryName(ObjFileSet.Normalise(name)) ?? "";

    private static Vector3 SafeNormal(Vector3 n) => n.LengthSquared() > 1e-12f ? Vector3.Normalize(n) : Vector3.UnitY;

    private static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);

    private static (int V, int T, int N) Corner(string s, int nv, int nt, int nn)
    {
        var p = s.Split('/');
        static int Index(string[] p, int i, int count) =>
            i < p.Length && p[i].Length > 0 && int.TryParse(p[i], out int k) ? (k > 0 ? k - 1 : count + k) : -1;
        return (Index(p, 0, nv), Index(p, 1, nt), Index(p, 2, nn));
    }

    private static void Triangle(List<float> o, Material? m, List<Vector3> pos, List<Vector2> uv, List<Vector3> nrm,
        (int V, int T, int N) a, (int V, int T, int N) b, (int V, int T, int N) c)
    {
        var face = Vector3.Cross(pos[b.V] - pos[a.V], pos[c.V] - pos[a.V]);
        face = face.LengthSquared() > 1e-12f ? Vector3.Normalize(face) : Vector3.UnitY;
        bool textured = m?.Texture is not null;
        foreach (var k in new[] { a, b, c })
        {
            var p = pos[k.V];
            var n = k.N >= 0 && k.N < nrm.Count ? nrm[k.N] : face;
            o.AddRange([p.X, p.Y, p.Z, n.X, n.Y, n.Z]);
            if (textured)
            {
                var t = k.T >= 0 && k.T < uv.Count ? uv[k.T] : Vector2.Zero;
                o.AddRange([t.X, 1 - t.Y, 0]);
            }
            else
            {
                var kd = m?.Kd ?? new Vector3(0.7f);
                o.AddRange([kd.X, kd.Y, kd.Z]);
            }
        }
    }

    private static void ReadMtl(IEnumerable<string> lines, string folder, Source source, Dictionary<string, Material> into)
    {
        string? name = null;
        var kd = new Vector3(0.8f);
        ModelTexture? tex = null;
        void Flush()
        {
            if (name is not null) into[name] = new Material(kd, tex);
        }
        foreach (var raw in lines)
        {
            var f = ObjFileSet.Fields(raw);
            if (f.Length == 0) continue;
            switch (f[0])
            {
                case "newmtl":
                    Flush();
                    name = string.Join(' ', f[1..]);
                    kd = new Vector3(0.8f);
                    tex = null;
                    break;
                case "Kd" when f.Length >= 4: kd = new Vector3(F(f[1]), F(f[2]), F(f[3])); break;
                case "map_Kd" when ObjFileSet.TextureReference(f) is { } file:
                    tex = source.Texture(folder, file);
                    break;
            }
        }
        Flush();
    }
}
