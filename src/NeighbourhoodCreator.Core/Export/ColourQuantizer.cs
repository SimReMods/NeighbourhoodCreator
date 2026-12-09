namespace NeighbourhoodCreator.Core.Export;

/// <summary>
/// Reduces an image to 15-bit colour (5 bits per channel) with ordered dithering. The game's map art is 8-bit and
/// dithered, so its grain sits on single pixels; doing the same to the baked 800x600 picture gives that texture.
/// </summary>
public static class ColourQuantizer
{
    // 4x4 Bayer matrix, thresholds 0..15.
    private static readonly int[] Bayer = [0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5];

    public static RgbImage Dither15(RgbImage image)
    {
        var px = image.Pixels;
        for (int y = 0; y < image.Height; y++)
        for (int x = 0; x < image.Width; x++)
        {
            float t = (Bayer[(y & 3) * 4 + (x & 3)] + 0.5f) / 16f;
            int i = (y * image.Width + x) * 3;
            for (int c = 0; c < 3; c++)
            {
                int level = Math.Min(31, (int)(px[i + c] / 255f * 31f + t));
                px[i + c] = (byte)(level * 255 / 31);
            }
        }
        return image;
    }
}
