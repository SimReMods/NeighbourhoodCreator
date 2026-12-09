using NeighbourhoodCreator.Editor.Rendering.Gl;
using NeighbourhoodCreator.Core.Model;
using Silk.NET.OpenGL;

namespace NeighbourhoodCreator.Editor.Rendering;

/// <summary>
/// Textures for drawing the lot-ground layer as the game draws a lot's ground:
/// <list type="bullet">
/// <item><see cref="Palette"/>: 32 x 32. Row y = swatch id: flat sunlit ground by day for each of the 32 grass rows
/// (bare → grass end, the game's colour table at shade 13); row 16 + id: the same 60 shades darker, for blades.</item>
/// <item><see cref="Blades"/>: the game's blade texture for the middle zoom (128 x 64, seed 22222): R = the streak's
/// reveal threshold, G = its darkness. A pixel shows a blade where the threshold is at or below
/// 0.35 × grass + a zoom term, as the game draws them.</item>
/// </list>
/// </summary>
public sealed class GroundTextures : IDisposable
{
    public const int BladeWidth = 128, BladeHeight = 64;
    public Texture2D Palette { get; }
    public Texture2D Blades { get; }

    public GroundTextures(GL gl)
    {
        Palette = new Texture2D(gl, 32, 32, InternalFormat.Rgba8, PixelFormat.Rgba, PixelType.UnsignedByte);
        Palette.Upload<byte>(BuildPalette());
        Blades = new Texture2D(gl, BladeWidth, BladeHeight, InternalFormat.Rgba8, PixelFormat.Rgba, PixelType.UnsignedByte, repeat: true);
        Blades.Upload<byte>(BuildBlades());
    }

    private static byte[] BuildPalette()
    {
        var rgba = new byte[32 * 32 * 4];
        foreach (var s in GroundSwatches.All)
            for (int row = 0; row < 32; row++)
            {
                foreach (var (y, shade) in new[] { (s.Id, GroundSwatch.FlatShade), (16 + s.Id, GroundSwatch.FlatShade + 60) })
                {
                    var (r, g, b) = s.Colour(row, shade);
                    int k = (y * 32 + row) * 4;
                    rgba[k] = r; rgba[k + 1] = g; rgba[k + 2] = b; rgba[k + 3] = 255;
                }
            }
        return rgba;
    }

    /// <summary>
    /// The second streak set of the game's blade texture (the one the grass density reveals): streak i lies in column
    /// i mod width, starting at a random row, with a reveal threshold falling from 1 to 0 as streaks are laid down (the
    /// last 2,501 always shown) and a random darkness. Generators as in the game: a random generator seeded with
    /// 22222 for values, an unseeded 16-bit generator (started at 1) for the rows.
    /// </summary>
    private static byte[] BuildBlades()
    {
        const int w = BladeWidth, h = BladeHeight, seed = 22222, first = 2500, total = 12000;
        var t = new byte[w * h * 4];
        uint a = seed, r16 = 1;
        uint SimRand()
        {
            uint lo = a & 0xFFFF, hi = a >> 16;
            a = unchecked(a * 1103515245u + 12345u);
            return unchecked(1103515245u * hi + 16838u * lo + ((20077u * lo + 12345u) >> 16));
        }
        int R16(int m)
        {
            r16 = unchecked(20077u * (r16 & 0xFFFF) + 12345u);
            return (int)((r16 >> 16) & 0x7FFF) % m;
        }
        int steps = total - first;
        float inv = 1f / (total - first);
        for (int i = total; i >= 0; i--)
        {
            float f = Math.Clamp(steps * inv, 0, 1);
            int ramp = (int)(f * 255 + 0.5f) & 255;
            if (ramp == 0) ramp = 1;
            SimRand();   // streak length: one pixel at this zoom
            byte dark = (byte)(SimRand() & 255);
            int col = i % w, row = (R16(0x2000) / 3) % h;
            int px = col + w * row;
            t[4 * px] = (byte)ramp;
            t[4 * px + 1] = dark;
            t[4 * px + 3] = 255;
            steps--;
        }
        return t;
    }

    public void Dispose()
    {
        Palette.Dispose();
        Blades.Dispose();
    }
}
