namespace NeighbourhoodCreator.Core.Model;

/// <summary>
/// One of the game's lot ground swatches, picked per lot with the lot's global 52: a grass end and a bare
/// end, each a light (sunlit) and a dark (full shade) colour. Per tile the game picks a row between the two ends from
/// the tile's grass amount, and a shade between light and dark from the sun (flat open ground by day: shade 13 of 127).
/// Ids 1-6 are the game's own; 7 and up are new ones that need a modified game.
/// </summary>
public sealed record GroundSwatch(int Id, string Name, uint GrassLight, uint GrassDark, uint BareLight, uint BareDark,
    bool BladeDots = false, bool NeedsPatch = false)
{
    /// <summary>The colour-table row for a grass amount (0 bare .. 1 full): 32 rows, 0 = bare end, 31 = grass end.</summary>
    public static int Row(float grass) => Math.Clamp((int)MathF.Round(grass * 31), 0, 31);

    /// <summary>Flat open ground by day (the game's straight-up sun gives shade 13 of its colour table).</summary>
    public const int FlatShade = 13;

    /// <summary>
    /// The game's colour-table cell: row blends bare → grass end, shade blends light → dark (stored 8 shades lighter,
    /// a leftover of the old software dither), quantised to 16-bit 5-6-5 like the game's table. RGB 0..255.
    /// </summary>
    public (byte R, byte G, byte B) Colour(int row, int shade)
    {
        float t = row / 31f;
        uint light = Mix(BareLight, GrassLight, t), dark = Mix(BareDark, GrassDark, t);
        uint c = Mix(light, dark, Math.Clamp((shade - 8) / 128f, 0, 1));
        return Quantise565(c);
    }

    /// <summary>The colour of flat, sunlit ground with <paramref name="grass"/> (0..1) by day.</summary>
    public (byte R, byte G, byte B) Flat(float grass) => Colour(Row(grass), FlatShade);

    private static uint Mix(uint a, uint b, float f)
    {
        uint o = 0;
        foreach (int sh in new[] { 16, 8, 0 })
        {
            int x = (int)((a >> sh) & 255), y = (int)((b >> sh) & 255);
            int c = Math.Clamp((int)((y - x) * f + x), 0, 255);
            o |= (uint)c << sh;
        }
        return o;
    }

    private static (byte, byte, byte) Quantise565(uint c)
    {
        int r = (int)((c >> 16) & 255) >> 3, g = (int)((c >> 8) & 255) >> 2, b = (int)(c & 255) >> 3;
        return ((byte)(r == 31 ? 255 : r * 8), (byte)(g == 63 ? 255 : g * 4), (byte)(b == 31 ? 255 : b * 8));
    }
}

/// <summary>The lot ground swatches the editor knows (the game's six, then the proposed new ones).</summary>
public static class GroundSwatches
{
    public const int Dirt = 1, Sand = 2, Snow = 3, Leaves = 4, Soil = 5, Clouds = 6;

    public static IReadOnlyList<GroundSwatch> All { get; } =
    [
        new(1, "Dirt", 0x50743B, 0x0E3508, 0x9D7541, 0x513C12),
        new(2, "Sand", 0x50743B, 0x0E3508, 0xDCD2AA, 0xBDB38B),
        new(3, "Snow", 0xE6F0FF, 0xA1B4D2, 0x9D7541, 0x513C12, BladeDots: true),
        new(4, "Leaves", 0x907A38, 0x683C20, 0x754B28, 0x3A260E),
        new(5, "Soil", 0x505C48, 0x0E180A, 0x5A482B, 0x47460F),
        new(6, "Clouds", 0xE6F0FF, 0xA1B4D2, 0x14148C, 0x14148C, BladeDots: true),
        // Proposed (need a modified game): same pattern, light-to-dark spread like the shipped ones.
        new(7, "Savanna", 0x9A9446, 0x4A4A12, 0xB88A55, 0x6B4A22, NeedsPatch: true),
        new(8, "Red earth", 0x6E7A3A, 0x283010, 0xB25E3A, 0x62301A, NeedsPatch: true),
        new(9, "Forest floor", 0x3E6A30, 0x0A2808, 0x4E3A26, 0x24180C, NeedsPatch: true),
        new(10, "Gravel", 0x5E7A48, 0x1A3010, 0x9A968C, 0x5A5650, BladeDots: true, NeedsPatch: true),
        new(11, "Tropical", 0x3E8A3A, 0x0A3A10, 0xE8D9A8, 0xC8B888, NeedsPatch: true),
        new(12, "Volcanic", 0x4F6A3A, 0x12280C, 0x4A4642, 0x26221E, BladeDots: true, NeedsPatch: true),
        new(13, "Frost", 0xA8B8A0, 0x6A7A6A, 0x8E8070, 0x4E4438, BladeDots: true, NeedsPatch: true),
        new(14, "Marsh", 0x56683A, 0x1A2410, 0x5C4A30, 0x2E2416, NeedsPatch: true),
        // Warm sandstone paving (the map-only Pavers colour), grass growing between the stones.
        new(15, "Pavers", 0x6E7A40, 0x283510, 0xD6B06E, 0x9A7F4F, NeedsPatch: true),
    ];

    public static GroundSwatch Get(int id) => All.FirstOrDefault(s => s.Id == id) ?? All[0];

    /// <summary>The swatch the unmodified game picks for a house number.</summary>
    public static int GameDefault(int houseId) => houseId switch
    {
        28 or 29 or (>= 46 and <= 48) => Sand,
        >= 40 and <= 42 => Snow,
        95 or 96 => Leaves,
        >= 90 and <= 94 => Soil,
        99 => Clouds,
        _ => Dirt,
    };
}
