using StbImageWriteSharp;

namespace NeighbourhoodCreator.Core.Export;

/// <summary>Top-down 24-bit RGB image.</summary>
public sealed class RgbImage
{
    public int Width { get; }
    public int Height { get; }
    public byte[] Pixels { get; }

    public RgbImage(int width, int height, byte[]? pixels = null)
    {
        Width = width;
        Height = height;
        Pixels = pixels ?? new byte[width * height * 3];
        if (Pixels.Length != width * height * 3) throw new ArgumentException("Pixel buffer size mismatch.");
    }

    /// <summary>Box-filter downscale by an integer factor (supersampling resolve).</summary>
    public RgbImage Downsample(int factor)
    {
        if (factor <= 1) return this;
        int w = Width / factor, h = Height / factor;
        var dst = new byte[w * h * 3];
        int n = factor * factor;
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        for (int c = 0; c < 3; c++)
        {
            int sum = 0;
            for (int dy = 0; dy < factor; dy++)
            for (int dx = 0; dx < factor; dx++)
                sum += Pixels[((y * factor + dy) * Width + x * factor + dx) * 3 + c];
            dst[(y * w + x) * 3 + c] = (byte)((sum + n / 2) / n);
        }
        return new RgbImage(w, h, dst);
    }

    /// <summary>Saves by extension: .bmp (24-bit), .png, .jpg/.jpeg.</summary>
    public void Save(string path, int jpegQuality = 92)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var fs = File.Create(path);
        var writer = new ImageWriter();
        switch (Path.GetExtension(path).ToLowerInvariant())
        {
            case ".bmp": writer.WriteBmp(Pixels, Width, Height, ColorComponents.RedGreenBlue, fs); break;
            case ".png": writer.WritePng(Pixels, Width, Height, ColorComponents.RedGreenBlue, fs); break;
            case ".jpg" or ".jpeg": writer.WriteJpg(Pixels, Width, Height, ColorComponents.RedGreenBlue, fs, jpegQuality); break;
            default: throw new NotSupportedException($"Unsupported image type '{Path.GetExtension(path)}'.");
        }
    }
}
