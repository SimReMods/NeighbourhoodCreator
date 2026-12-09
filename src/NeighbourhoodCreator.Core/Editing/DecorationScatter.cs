using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Core.Editing;

/// <summary>
/// Scatters decorations (forests, bushes, rocks) inside a brush, avoiding roads and water. Plants (decorations with a
/// game object GUID) may also stand inside lots, border included but never on a road strip; there they snap to the
/// tiles their game object covers (a big tree covers up to 3x4 tiles) and never share a tile, as each stands for a
/// real object on the game lot.
/// </summary>
public sealed class DecorationScatter
{
    private readonly Random _rng;

    public DecorationScatter(int seed = 1234) => _rng = new Random(seed);

    public sealed record Settings(DecorationKind Kind, float Density, float MinScale = 0.8f, float MaxScale = 1.3f, float Spacing = 1.1f,
        uint Plant = 0)
    {
        public static Settings ForPlant(PlantType p, float density, float minScale = 0.8f, float maxScale = 1.3f) =>
            new(p.Shape, density, minScale, maxScale, SpacingFor(p.Shape), p.Guid);
    }

    /// <summary>Minimum distance between neighbours of a shape (tiles, at scale 1).</summary>
    public static float SpacingFor(DecorationKind kind) => kind switch
    {
        DecorationKind.Conifer => 1.3f,
        DecorationKind.Deciduous or DecorationKind.Palm => 1.7f,
        DecorationKind.Boulder => 1.5f,
        _ => 0.8f,
    };

    /// <summary>
    /// Places up to Density * area / 100 * dt items (Density = items per 100 tiles²), keeping a minimum spacing.
    /// Returns the number placed.
    /// </summary>
    public int Scatter(Neighbourhood nb, float cx, float cz, float radius, Settings s, float dt = 1) =>
        Scatter(nb, cx, cz, radius, [s], dt);

    /// <summary>As above, each item drawn at random from <paramref name="choices"/> (a mixed forest or flower bed).</summary>
    public int Scatter(Neighbourhood nb, float cx, float cz, float radius, IReadOnlyList<Settings> choices, float dt = 1)
    {
        if (choices.Count == 0) return 0;
        var s = choices[0];
        float area = MathF.PI * radius * radius;
        float expected = s.Density * area / 100f * dt;
        int count = (int)expected + (_rng.NextSingle() < expected % 1 ? 1 : 0);
        int placed = 0;
        for (int k = 0; k < count; k++)
        {
            float a = _rng.NextSingle() * MathF.Tau;
            float d = radius * MathF.Sqrt(_rng.NextSingle());
            float x = cx + MathF.Cos(a) * d, z = cz + MathF.Sin(a) * d;
            if (TryPlace(nb, x, z, choices[_rng.Next(choices.Count)])) placed++;
        }
        return placed;
    }

    public bool TryPlace(Neighbourhood nb, float x, float z, Settings s)
    {
        float scale = s.MinScale + (s.MaxScale - s.MinScale) * _rng.NextSingle();
        var lot = LotAt(nb, x, z);
        if (lot is not null)
        {
            // On a lot the plant becomes a real object: one of the four game directions, snapped to its tiles.
            if (FitOnLot(nb, lot, s.Kind, s.Plant, x, z, _rng.Next(4), scale, (byte)_rng.Next(4)) is not { } d) return false;
            nb.Decorations.Add(d);
            return true;
        }
        if (!CanPlaceAt(nb, x, z, s.Plant != 0)) return false;
        float minD = s.Spacing * scale;
        foreach (var o in nb.Decorations.Items)
        {
            float dx = o.X - x, dz = o.Z - z;
            if (dx * dx + dz * dz < minD * minD) return false;
        }
        nb.Decorations.Add(new Decoration(s.Kind, x, z, scale, _rng.NextSingle() * MathF.Tau, (byte)_rng.Next(4), s.Plant));
        return true;
    }

    /// <summary>
    /// A plant on <paramref name="lot"/> near (x, z) facing <paramref name="quarter"/> quarter turns, snapped so its
    /// footprint lines up with tiles and centred on it; null when the object cannot be placed (not a placeable game
    /// object) or any tile it covers is off the lot's inner tiles, on a road strip, under water or taken by another
    /// plant.
    /// </summary>
    public static Decoration? FitOnLot(Neighbourhood nb, Lot lot, DecorationKind kind, uint plant, float x, float z, int quarter,
        float scale = 1, byte variant = 0)
    {
        if (!PlaceableObjectCatalog.Contains(plant)) return null;
        (x, z) = PlantFootprint.Snap(plant, quarter, x, z);
        var tiles = PlantFootprint.Tiles(plant, quarter, x, z).ToList();
        var inner = lot.Footprint.Inflate(-1);
        foreach (var (tx, tz) in tiles)
        {
            float cx = tx + 0.5f, cz = tz + 0.5f;
            // the lot's outer row is off the lot for the game
            if (!inner.Contains(cx, cz) || !CanPlaceAt(nb, cx, cz, isPlant: true)) return null;
        }
        var taken = new HashSet<(int, int)>(nb.Decorations.Items
            .Where(d => d.Plant != 0 && lot.Footprint.Contains(d.X, d.Z))
            .SelectMany(PlantFootprint.Tiles));
        if (tiles.Any(taken.Contains)) return null;
        return new Decoration(kind, x, z, scale, quarter * MathF.PI / 2, variant, plant);
    }

    /// <summary>The lot whose square contains the point, if any.</summary>
    public static Lot? LotAt(Neighbourhood nb, float x, float z) =>
        nb.Lots.FirstOrDefault(l => l.Footprint.Contains(x, z));

    public static bool CanPlaceAt(Neighbourhood nb, float x, float z, bool isPlant = false)
    {
        if (x < 0 || z < 0 || x >= nb.WorldSize || z >= nb.WorldSize) return false;
        if (nb.Terrain.Sample(x, z) < nb.Settings.WaterLevel + 0.15f) return false;
        foreach (var lot in nb.Lots)
        {
            if (!lot.Footprint.Contains(x, z)) continue;
            // Inside a lot: anywhere but its road strips (the strip tiles are road, sidewalk and curb).
            return isPlant && !lot.RoadStrips.Any(s => s.Contains(x, z));
        }
        if (nb.Roads.IsRoadAt(x, z) || nb.Roads.IsRoadAt(x + 1, z) || nb.Roads.IsRoadAt(x - 1, z) ||
            nb.Roads.IsRoadAt(x, z + 1) || nb.Roads.IsRoadAt(x, z - 1)) return false;
        return true;
    }
}
