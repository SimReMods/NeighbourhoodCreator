using System.Globalization;

namespace NeighbourhoodCreator.Core.Model;

/// <summary>
/// Finds textured props given as plain OBJ + MTL + PNG, one folder per model: root/&lt;group&gt;/&lt;category&gt;/&lt;name&gt;/&lt;name&gt;.obj
/// (e.g. Assets/ObjProps/Sims2/landmark/neighborhoodSilo/neighborhoodSilo.obj). The OBJ is Z-up in tiles, origin at the
/// object's placement point; its footprint is read from the vertices. Catalogue heading: "&lt;group&gt; · &lt;category&gt;".
/// </summary>
public static class ObjPropScanner
{
    public static IEnumerable<MapPropType> Scan(string root)
    {
        if (!Directory.Exists(root)) yield break;
        foreach (var obj in Directory.EnumerateFiles(root, "*.obj", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            var rel = Path.GetRelativePath(root, obj).Replace('\\', '/');
            var parts = rel.Split('/');
            string name = Path.GetFileNameWithoutExtension(obj);
            string group = parts.Length >= 3 ? $"{Spaced(parts[0])} · {parts[1]}" : parts.Length == 2 ? Spaced(parts[0]) : "Imported";
            var (fx, fz) = Footprint(obj);
            yield return new MapPropType("obj/" + rel[..^4], Pretty(name), null, fx, fz, DefaultScale(parts), group, obj);
        }
    }

    /// <summary>
    /// The scale a prop is placed at by default. The Sims 2 trees (Sims2/flora) are modelled for its neighbourhoods,
    /// where they come out far bigger than the trees on The Sims 1 maps: 0.4 matches those.
    /// </summary>
    private static float DefaultScale(string[] parts) =>
        parts.Length >= 2 && parts[0] == "Sims2" && parts[1] == "flora" ? 0.4f : 1f;

    /// <summary>Ground size in tiles along editor X (OBJ x) and Z (OBJ y), symmetric about the placement point.</summary>
    private static (int X, int Z) Footprint(string path)
    {
        float rx = 0.5f, rz = 0.5f;
        foreach (var line in File.ReadLines(path))
        {
            if (line.Length < 2 || line[0] != 'v' || line[1] != ' ') continue;
            var f = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (f.Length < 4) continue;
            rx = MathF.Max(rx, MathF.Abs(float.Parse(f[1], CultureInfo.InvariantCulture)));
            rz = MathF.Max(rz, MathF.Abs(float.Parse(f[2], CultureInfo.InvariantCulture)));
        }
        return ((int)MathF.Ceiling(rx * 2), (int)MathF.Ceiling(rz * 2));
    }

    /// <summary>"Sims2" → "Sims 2".</summary>
    private static string Spaced(string s) =>
        string.Concat(s.Select((c, i) => i > 0 && char.IsDigit(c) && !char.IsDigit(s[i - 1]) ? " " + c : c.ToString()));

    /// <summary>"neighborhoodRuinStonehenge" → "Ruin stonehenge".</summary>
    private static string Pretty(string name)
    {
        foreach (var prefix in new[] { "neighborhood_", "neighborhood", "neigborhood" })
            if (name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && name.Length > prefix.Length)
            {
                name = name[prefix.Length..];
                break;
            }
        var words = new List<string>();
        var cur = new System.Text.StringBuilder();
        foreach (char c in name.Replace('_', ' '))
        {
            if ((char.IsUpper(c) && cur.Length > 0 && !char.IsUpper(cur[^1])) || c == ' ')
            {
                if (cur.Length > 0) words.Add(cur.ToString());
                cur.Clear();
                if (c == ' ') continue;
            }
            cur.Append(c);
        }
        if (cur.Length > 0) words.Add(cur.ToString());
        var text = string.Join(' ', words).ToLowerInvariant();
        return text.Length == 0 ? name : char.ToUpperInvariant(text[0]) + text[1..];
    }
}
