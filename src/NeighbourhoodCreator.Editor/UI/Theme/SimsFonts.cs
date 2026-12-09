using Hexa.NET.ImGui;

namespace NeighbourhoodCreator.Editor.UI.Theme;

/// <summary>
/// Comic Sans MS, the face the game's UI uses. The font is not redistributable, so it is loaded from the system
/// (or from a <c>fonts/</c> folder next to the executable); ImGui's default font is the fallback.
/// Glyphs are rasterised on demand at the framebuffer scale, so text stays sharp on Retina displays.
/// </summary>
public static class SimsFonts
{
    public const float BodySize = 16, TitleSize = 22, LabelSize = 15;

    public static ImFontPtr Body { get; private set; }
    public static ImFontPtr Bold { get; private set; }
    public static ImFontPtr Title { get; private set; }
    public static bool UsingComicSans { get; private set; }

    private static readonly string[] RegularCandidates =
    [
        "fonts/Comic Sans MS.ttf", "fonts/comic.ttf",
        "/System/Library/Fonts/Supplemental/Comic Sans MS.ttf", "/Library/Fonts/Comic Sans MS.ttf",
        @"C:\Windows\Fonts\comic.ttf", "/usr/share/fonts/truetype/msttcorefonts/Comic_Sans_MS.ttf",
    ];

    private static readonly string[] BoldCandidates =
    [
        "fonts/Comic Sans MS Bold.ttf", "fonts/comicbd.ttf",
        "/System/Library/Fonts/Supplemental/Comic Sans MS Bold.ttf", "/Library/Fonts/Comic Sans MS Bold.ttf",
        @"C:\Windows\Fonts\comicbd.ttf", "/usr/share/fonts/truetype/msttcorefonts/Comic_Sans_MS_Bold.ttf",
    ];

    /// <summary>Adds the fonts to the atlas; call once the ImGui context exists, before the first frame.</summary>
    public static unsafe void Load()
    {
        var io = ImGui.GetIO();
        string? regular = Find(RegularCandidates), bold = Find(BoldCandidates) ?? regular;
        UsingComicSans = regular is not null;
        if (regular is null)
        {
            Body = Bold = Title = io.Fonts.AddFontDefault();
            return;
        }
        // Hexa's ImGui rasterises with FreeType; unhinted glyphs keep the font's own advances (as stb_truetype did),
        // so text is laid out at the same widths as before.
        io.Fonts.FontLoaderFlags = (uint)ImGuiFreeTypeLoaderFlags.NoHinting;
        Body = io.Fonts.AddFontFromFileTTF(regular, BodySize);
        Bold = io.Fonts.AddFontFromFileTTF(bold!, BodySize);
        Title = io.Fonts.AddFontFromFileTTF(bold!, TitleSize);
        io.FontDefault = Body;
        ImGui.GetStyle().FontSizeBase = BodySize;
    }

    /// <summary>Makes <paramref name="font"/> current at the size it was added with (ImGui keeps the current size otherwise).</summary>
    public static void Push(ImFontPtr font) => ImGui.PushFont(font, font.LegacySize);

    private static string? Find(IEnumerable<string> candidates) =>
        candidates.Select(p => Path.IsPathRooted(p) ? p : Path.Combine(AppContext.BaseDirectory, p)).FirstOrDefault(File.Exists);
}
