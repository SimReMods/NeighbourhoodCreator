using System.Numerics;
using Hexa.NET.ImGui;

namespace NeighbourhoodCreator.Editor.UI.Theme;

/// <summary>Colours sampled from the game's UI art (panel background, neighbourhood banner, round buttons).</summary>
public static class SimsPalette
{
    // Panel / banner gradient (left → right).
    public static readonly Vector4 Lavender = Rgb(0x7b, 0x7b, 0x9c);
    public static readonly Vector4 Periwinkle = Rgb(0x52, 0x52, 0x8c);
    public static readonly Vector4 BannerLeft = Rgb(0x66, 0x66, 0x93);
    public static readonly Vector4 BannerMid = Rgb(0x36, 0x36, 0x73);
    public static readonly Vector4 Navy = Rgb(0x00, 0x00, 0x52);
    public static readonly Vector4 DeepNavy = Rgb(0x00, 0x00, 0x31);
    public static readonly Vector4 NavyEdge = Rgb(0x10, 0x10, 0x5a);
    public static readonly Vector4 Rim = Rgb(0x41, 0x41, 0x7b);
    public static readonly Vector4 RimDark = Rgb(0x2a, 0x2a, 0x5c);
    public static readonly Vector4 Highlight = Rgb(0xa8, 0xa8, 0xcc);

    // Round buttons.
    public static readonly Vector4 ButtonFill = Rgb(0x05, 0x16, 0xa0);
    public static readonly Vector4 ButtonFillDark = Rgb(0x00, 0x08, 0x62);
    public static readonly Vector4 Ring = Rgb(0xc4, 0xc8, 0xd6);
    public static readonly Vector4 Cyan = Rgb(0x06, 0xc8, 0xd3);
    public static readonly Vector4 Disabled = Rgb(0x6a, 0x6c, 0x8f);

    // Dialog pill buttons and frames.
    public static readonly Vector4 Pill = Rgb(0x00, 0x51, 0x8a);
    public static readonly Vector4 PillLight = Rgb(0x4c, 0x9b, 0xd2);
    public static readonly Vector4 PillHover = Rgb(0x0c, 0x6c, 0xae);
    public static readonly Vector4 Frame = Rgb(0x00, 0x00, 0x3a);
    public static readonly Vector4 FrameBorder = Rgb(0x3c, 0x3c, 0x70);

    // Text.
    public static readonly Vector4 Text = Rgb(0xee, 0xee, 0xf8);
    public static readonly Vector4 TextDim = Rgb(0xa0, 0xa2, 0xc8);
    public static readonly Vector4 Title = Rgb(0xff, 0xe8, 0x7c);
    public static readonly Vector4 Shadow = new(0, 0, 0.08f, 0.85f);

    public static readonly Vector4 Good = Rgb(0x6c, 0xf0, 0x7a);
    public static readonly Vector4 Warn = Rgb(0xff, 0xd8, 0x48);
    public static readonly Vector4 Bad = Rgb(0xff, 0x60, 0x58);

    public static uint U32(Vector4 c) => ImGui.GetColorU32(c);
    public static uint U32(Vector4 c, float alpha) => ImGui.GetColorU32(c with { W = alpha });

    /// <summary>Colour of the banner/panel gradient at a fraction of its width.</summary>
    public static Vector4 BannerAt(float t) =>
        t < 0.5f ? Vector4.Lerp(BannerLeft, BannerMid, t * 2) : Vector4.Lerp(BannerMid, Navy, (t - 0.5f) * 2);

    private static Vector4 Rgb(int r, int g, int b) => new(r / 255f, g / 255f, b / 255f, 1);
}
