using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Editor.Rendering;

/// <summary>CPU-generated, seamlessly tiling textures (terrain materials, macro variation, water noise).</summary>
public static class ProceduralTextures
{
    public const int MaterialSize = 256;

    private static float Hash(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 982451653);
            h = (h ^ (h >> 13)) * 1274126177;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / (float)0xFFFFFF;
        }
    }

    /// <summary>Value noise that repeats every <paramref name="period"/> lattice cells.</summary>
    private static float Periodic(float x, float y, int period, int seed)
    {
        int xi = (int)MathF.Floor(x), yi = (int)MathF.Floor(y);
        float tx = x - xi, ty = y - yi;
        tx = tx * tx * (3 - 2 * tx);
        ty = ty * ty * (3 - 2 * ty);
        int x0 = Mod(xi, period), x1 = Mod(xi + 1, period), y0 = Mod(yi, period), y1 = Mod(yi + 1, period);
        float a = Hash(x0, y0, seed), b = Hash(x1, y0, seed), c = Hash(x0, y1, seed), d = Hash(x1, y1, seed);
        return a + (b - a) * tx + (c - a) * ty + (a - b - c + d) * tx * ty;
    }

    private static int Mod(int a, int m) => ((a % m) + m) % m;

    /// <summary>Tileable fBm over a size x size image; <paramref name="cells"/> lattice cells at the base octave.</summary>
    public static float[] Fbm(int size, int cells, int octaves, int seed, float stretchY = 1)
    {
        var data = new float[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float sum = 0, amp = 0.5f, norm = 0;
            int period = cells;
            for (int o = 0; o < octaves; o++)
            {
                float fx = x / (float)size * period, fy = y / (float)size * period;
                sum += Periodic(fx, fy * stretchY, period, seed + o * 17) * amp;
                norm += amp;
                amp *= 0.5f;
                period *= 2;
            }
            data[y * size + x] = sum / norm;
        }
        return data;
    }

    /// <summary>
    /// A material's look, matched to the game's neighbourhood art: a gentle variation over several tiles
    /// (<paramref name="Cells"/> lattice cells per texture repeat, <paramref name="Contrast"/>) and a fine speckle about a
    /// quarter tile across (<paramref name="Speckle"/>), which comes out as the per-pixel grain of the game's map.
    /// </summary>
    private sealed record Look(byte[] Base, byte[] Dark, byte[] Light, int Cells, float Contrast, int Seed, float Speckle = 0, float StretchY = 1);

    // Map-only materials; cliff rock sampled from the Unleashed map (NScreen_unleashed.bmp): (101,92,79)..(154,155,147).
    private static readonly Dictionary<TerrainMaterial, Look> MapOnlyLooks = new()
    {
        [TerrainMaterial.Rock] = new([124, 116, 100], [96, 88, 76], [150, 146, 134], 6, 0.5f, 6, 0.5f),
        [TerrainMaterial.Mud] = new([82, 68, 48], [64, 52, 38], [100, 84, 60], 3, 0.6f, 8, 0.2f),
        // Studio Town: pale concrete lots (152,152,140), pink paving (190,120,130); Magic Town's clay field (sandstone pavers are a swatch).
        [TerrainMaterial.Concrete] = new([150, 151, 140], [138, 142, 132], [158, 158, 148], 2, 0.04f, 9, 0.08f),
        [TerrainMaterial.Brick] = new([196, 124, 132], [170, 100, 110], [214, 146, 152], 2, 0.1f, 10, 0.16f),
        [TerrainMaterial.Clay] = new([170, 118, 46], [140, 94, 34], [192, 140, 62], 2, 0.3f, 12, 0.18f),
    };

    /// <summary>
    /// A material's look. Swatch textures are drawn from the game's swatch palette in the terrain shader; their layer
    /// here is only a plain stand-in in the swatch end's flat colour.
    /// </summary>
    private static Look LookFor(TerrainMaterial m)
    {
        if (MapOnlyLooks.TryGetValue(m, out var look)) return look;
        var sw = GroundSwatches.Get(TerrainMaterials.Swatch(m));
        var (r, g, b) = sw.Flat(TerrainMaterials.IsGrassEnd(m) ? 1 : 0);
        byte[] c = [r, g, b];
        return new Look(c, c, c, 2, 0, 20 + (int)m, 0);
    }

    /// <summary>Blocky per-texel noise (blocks of <paramref name="block"/> texels), tileable.</summary>
    private static float Grain(int x, int y, int block, int seed) => Hash(x / block, y / block, seed);

    /// <summary>A material's base colour (0..1), the centre its grain varies around.</summary>
    public static System.Numerics.Vector3 BaseColour(TerrainMaterial m)
    {
        var b = LookFor(m).Base;
        return new System.Numerics.Vector3(b[0] / 255f, b[1] / 255f, b[2] / 255f);
    }

    /// <summary>Multiplier that turns a material's default look into <paramref name="target"/> (0..255 RGB).</summary>
    public static System.Numerics.Vector3 TintTowards(TerrainMaterial m, int[] target)
    {
        var b = LookFor(m).Base;
        return new System.Numerics.Vector3(target[0] / (float)b[0], target[1] / (float)b[1], target[2] / (float)b[2]);
    }

    /// <summary>One RGBA layer per <see cref="TerrainMaterial"/>, in enum order.</summary>
    public static List<byte[]> MaterialLayers()
    {
        var layers = new List<byte[]>();
        foreach (var m in Enum.GetValues<TerrainMaterial>())
        {
            var look = LookFor(m);
            var n = Fbm(MaterialSize, look.Cells, 3, look.Seed, look.StretchY);
            var rgba = new byte[MaterialSize * MaterialSize * 4];
            for (int i = 0; i < n.Length; i++)
            {
                int x = i % MaterialSize, y = i / MaterialSize;
                float t = Math.Clamp(0.5f + (n[i] - 0.5f) * 2.2f * look.Contrast, 0, 1);
                // Grain about one map pixel across (5 texels; a tile is 18 texels and 4 px wide), finer on top.
                float g = Grain(x, (int)(y / look.StretchY), 5, look.Seed + 100) * 0.75f + Grain(x, y, 2, look.Seed + 200) * 0.25f;
                float s = (g - 0.5f) * look.Speckle * 2;
                for (int ch = 0; ch < 3; ch++)
                {
                    float v = t < 0.5f ? Lerp(look.Dark[ch], look.Base[ch], t * 2) : Lerp(look.Base[ch], look.Light[ch], (t - 0.5f) * 2);
                    v *= 1 + s;
                    rgba[i * 4 + ch] = (byte)Math.Clamp(v, 0, 255);
                }
                rgba[i * 4 + 3] = 255;
            }
            layers.Add(rgba);
        }
        return layers;
    }

    /// <summary>Two independent noise fields in R and G (RGBA8), tileable.</summary>
    public static byte[] NoiseRg(int size, int cellsR, int cellsG, int seed)
    {
        var r = Fbm(size, cellsR, 5, seed);
        var g = Fbm(size, cellsG, 5, seed + 50);
        var rgba = new byte[size * size * 4];
        for (int i = 0; i < r.Length; i++)
        {
            rgba[i * 4] = (byte)(Math.Clamp(0.5f + (r[i] - 0.5f) * 2f, 0, 1) * 255);
            rgba[i * 4 + 1] = (byte)(Math.Clamp(0.5f + (g[i] - 0.5f) * 2f, 0, 1) * 255);
            rgba[i * 4 + 3] = 255;
        }
        return rgba;
    }

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;
}
