using System.Numerics;
using System.Reflection;
using NeighbourhoodCreator.Core.Model;
using NeighbourhoodCreator.Core.Persistence;

namespace NeighbourhoodCreator.Core.Generation;

/// <summary>
/// The Unleashed home map (Old Town), finished by hand and shipped as a map file (Model/Resources/OldTown.nhood): its
/// terrain, river, roads and trees recreated from the game's background, and the game's 41 lots with the houses'
/// sizes and margins at the game's map positions, the road grid's lines moved under their road strips.
/// </summary>
public static class DemoNeighbourhood
{
    private const string Resource = "NeighbourhoodCreator.Core.OldTown.nhood";

    /// <summary>A fresh copy of the Old Town map.</summary>
    public static Neighbourhood Build()
    {
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(Resource)
                      ?? throw new InvalidOperationException($"Missing resource {Resource}");
        return NeighbourhoodSerializer.Load(s);
    }

    /// <summary>Ground point whose terrain surface appears at the given map pixel.</summary>
    public static Vector2 Footprint(Neighbourhood nb, Vector2 mapPx)
    {
        float h = nb.Settings.BaseHeight;
        Vector2 g = default;
        for (int k = 0; k < 5; k++)
        {
            g = nb.Projection.MapToGround(mapPx, h);
            h = MathF.Max(nb.Terrain.Sample(g.X, g.Y), nb.Settings.WaterLevel);
        }
        return g;
    }
}
