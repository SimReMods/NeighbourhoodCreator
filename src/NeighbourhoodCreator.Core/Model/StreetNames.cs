using System.Globalization;
using System.Text;

namespace NeighbourhoodCreator.Core.Model;

/// <summary>Street names as the game shows them: "%s" stands for the house number.</summary>
public static class StreetNamesFile
{
    public static IReadOnlyList<string> DefaultStreetNames { get; } =
    [
        "%s Sim Lane", "%s Ridge Road", "%s First Avenue", "%s Ingleside Drive", "%s Happy Trail", "%s Maple Street",
        "%s Gunther Goth Highway", "%s Crumplebottom Court", "%s Elm Street", "%s Old Farm Circle", "%s Creepy Hollow",
    ];

    /// <summary>Longest name kept.</summary>
    public const int MaxNameLength = 200;

    /// <summary>
    /// A street name as a format string: the first "%s" stays (the number), every other '%' is doubled to print as
    /// itself, and it is cut to <see cref="MaxNameLength"/>.
    /// </summary>
    public static string ToFormat(string name)
    {
        var sb = new StringBuilder();
        bool number = false;
        for (int i = 0; i < name.Length && sb.Length < MaxNameLength; i++)
        {
            if (name[i] != '%') { sb.Append(name[i]); continue; }
            if (!number && i + 1 < name.Length && name[i + 1] == 's') { sb.Append("%s"); number = true; i++; }
            else sb.Append("%%");
        }
        return sb.ToString();
    }

    /// <summary>How the game shows <paramref name="name"/> for house <paramref name="houseNumber"/>.</summary>
    public static string Display(string name, int houseNumber)
    {
        var f = ToFormat(name);
        int at = f.IndexOf("%s", StringComparison.Ordinal);
        string Unescape(string t) => t.Replace("%%", "%");
        return at < 0 ? Unescape(f) : Unescape(f[..at]) + houseNumber.ToString(CultureInfo.InvariantCulture) + Unescape(f[(at + 2)..]);
    }
}
