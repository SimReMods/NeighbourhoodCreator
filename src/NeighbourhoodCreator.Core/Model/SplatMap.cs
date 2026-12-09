namespace NeighbourhoodCreator.Core.Model;

/// <summary>
/// The ground textures. The first 30 are the game's lot-ground swatches (<see cref="GroundSwatches"/>), two each:
/// the grass end and the bare end (index = (swatch id - 1) x 2, + 1 for bare). They blend freely like any texture;
/// a lot shows the one swatch painted most on it (<see cref="Lots.LotGroundResolver"/>). The rest are map-only
/// materials for the background art.
/// </summary>
public enum TerrainMaterial : byte
{
    DirtGrass = 0,
    DirtBare = 1,
    SandGrass = 2,
    SandBare = 3,
    SnowGrass = 4,
    SnowBare = 5,
    LeavesGrass = 6,
    LeavesBare = 7,
    SoilGrass = 8,
    SoilBare = 9,
    CloudsGrass = 10,
    CloudsBare = 11,
    SavannaGrass = 12,
    SavannaBare = 13,
    RedEarthGrass = 14,
    RedEarthBare = 15,
    ForestFloorGrass = 16,
    ForestFloorBare = 17,
    GravelGrass = 18,
    GravelBare = 19,
    TropicalGrass = 20,
    TropicalBare = 21,
    VolcanicGrass = 22,
    VolcanicBare = 23,
    FrostGrass = 24,
    FrostBare = 25,
    MarshGrass = 26,
    MarshBare = 27,
    PaversGrass = 28,
    PaversBare = 29,
    // Map-only (background art; a lot shows its swatch instead).
    Rock = 30,
    Mud = 31,
    Concrete = 32,
    Brick = 33,
    Clay = 34,
}

/// <summary>Helpers for <see cref="TerrainMaterial"/>: which swatch and end a texture is, and names.</summary>
public static class TerrainMaterials
{
    public const int SwatchEnds = 30;

    public static bool IsSwatchEnd(TerrainMaterial m) => (int)m < SwatchEnds;

    /// <summary>The swatch id (1..14) of a swatch end.</summary>
    public static int Swatch(TerrainMaterial m) => (int)m / 2 + 1;

    public static bool IsGrassEnd(TerrainMaterial m) => IsSwatchEnd(m) && (int)m % 2 == 0;

    public static TerrainMaterial For(int swatch, bool grassEnd) => (TerrainMaterial)((swatch - 1) * 2 + (grassEnd ? 0 : 1));

    public static IReadOnlyList<TerrainMaterial> MapOnly { get; } =
        [TerrainMaterial.Rock, TerrainMaterial.Mud, TerrainMaterial.Concrete, TerrainMaterial.Brick, TerrainMaterial.Clay];

    /// <summary>A material by name, accepting the regions' colour names (grass, lush and dry grass, dirt,
    /// sand, snow; lush grass is the forest floor's grass end).</summary>
    public static TerrainMaterial Parse(string name) => name switch
    {
        "Grass" => TerrainMaterial.DirtGrass,
        "LushGrass" => TerrainMaterial.ForestFloorGrass,   // its own texture: a map can measure both greens
        "DryGrass" or "Dirt" => TerrainMaterial.DirtBare,
        "Sand" => TerrainMaterial.SandBare,
        "Snow" => TerrainMaterial.SnowGrass,
        "Pavers" => TerrainMaterial.PaversBare,   // the pavers swatch's bare end
        _ => Enum.Parse<TerrainMaterial>(name),
    };
}

/// <summary>
/// Per-vertex blend weights for the terrain materials, aligned with the heightfield vertices.
/// Stored interleaved: one byte per texel per material, one per <see cref="TerrainMaterial"/>; weights sum to ~255.
/// </summary>
public sealed class SplatMap
{
    public const int Layers = 35;
    public int Resolution { get; }
    public float Spacing { get; }
    private readonly byte[] _weights;

    public int Version { get; private set; }

    public SplatMap(int resolution, float spacing, TerrainMaterial initial = TerrainMaterial.DirtGrass)
    {
        Resolution = resolution;
        Spacing = spacing;
        _weights = new byte[resolution * resolution * Layers];
        Fill(initial);
    }

    public Span<byte> Raw => _weights;

    public void Fill(TerrainMaterial m)
    {
        Array.Clear(_weights);
        for (int t = 0; t < Resolution * Resolution; t++) _weights[t * Layers + (int)m] = 255;
        MarkChanged();
    }

    public void MarkChanged()
    {
        Version++;
        _dirty = (0, 0, Resolution - 1, Resolution - 1);
    }

    /// <summary>Marks a change confined to texels i0..i1 x j0..j1 (renderers then upload only that part).</summary>
    public void MarkChanged(int i0, int j0, int i1, int j1)
    {
        Version++;
        _dirty = _dirty is { } d
            ? (Math.Min(d.I0, i0), Math.Min(d.J0, j0), Math.Max(d.I1, i1), Math.Max(d.J1, j1))
            : (i0, j0, i1, j1);
    }

    private (int I0, int J0, int I1, int J1)? _dirty;

    /// <summary>The texels changed since the last call (the renderer's upload), or null when none.</summary>
    public (int I0, int J0, int I1, int J1)? TakeDirty()
    {
        var d = _dirty;
        _dirty = null;
        return d;
    }

    public byte Get(int i, int j, TerrainMaterial m) => _weights[(j * Resolution + i) * Layers + (int)m];

    /// <summary>Pushes the texel's weights towards <paramref name="m"/> by <paramref name="amount"/> (0..1).</summary>
    public void Blend(int i, int j, TerrainMaterial m, float amount)
    {
        if (i < 0 || j < 0 || i >= Resolution || j >= Resolution || amount <= 0) return;
        amount = MathF.Min(amount, 1);
        int b = (j * Resolution + i) * Layers;
        int total = 0;
        for (int l = 0; l < Layers; l++)
        {
            float target = l == (int)m ? 255 : 0;
            float w = _weights[b + l] + (target - _weights[b + l]) * amount;
            _weights[b + l] = (byte)Math.Clamp((int)MathF.Round(w), 0, 255);
            total += _weights[b + l];
        }
        if (total == 0) _weights[b + (int)m] = 255;
    }

    /// <summary>
    /// Moves weight between each swatch's two ends (bare → grass, or grass → bare) by <paramref name="amount"/>
    /// (0..1), leaving which swatch is painted, and the map-only materials, as they are.
    /// </summary>
    public void ShiftGrass(int i, int j, bool towardsGrass, float amount)
    {
        if (i < 0 || j < 0 || i >= Resolution || j >= Resolution || amount <= 0) return;
        amount = MathF.Min(amount, 1);
        int b = (j * Resolution + i) * Layers;
        for (int k = 0; k < TerrainMaterials.SwatchEnds; k += 2)
        {
            int from = b + k + (towardsGrass ? 1 : 0), to = b + k + (towardsGrass ? 0 : 1);
            int move = (int)MathF.Round(_weights[from] * amount);
            if (move == 0 && _weights[from] > 0 && amount > 0.5f) move = _weights[from];
            _weights[from] = (byte)(_weights[from] - move);
            _weights[to] = (byte)Math.Min(255, _weights[to] + move);
        }
    }

    /// <summary>Dominant material at texel.</summary>
    public TerrainMaterial Dominant(int i, int j)
    {
        int b = (Math.Clamp(j, 0, Resolution - 1) * Resolution + Math.Clamp(i, 0, Resolution - 1)) * Layers;
        int best = 0;
        for (int l = 1; l < Layers; l++) if (_weights[b + l] > _weights[b + best]) best = l;
        return (TerrainMaterial)best;
    }
}
