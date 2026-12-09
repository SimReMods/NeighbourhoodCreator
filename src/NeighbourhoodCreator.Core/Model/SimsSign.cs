using System.Numerics;

namespace NeighbourhoodCreator.Core.Model;

/// <summary>
/// The small wooden "Sims" sign the game shows on the home and Old Town maps (it opens the credits). The game draws it
/// over the map art as a fixed 49x58 picture with its top-left corner at map pixel <see cref="PictureTopLeft"/>, so
/// it is not part of a map and never goes into the background image. The editor shows it as a model standing where
/// the picture is.
/// </summary>
public static class SimsSign
{
    /// <summary>Top-left corner of the game's picture of the sign on the 800x600 map.</summary>
    public static readonly Vector2 PictureTopLeft = new(195, 540);

    /// <summary>Where, in the picture, the model's origin (the ground under its left post) appears.</summary>
    public static readonly Vector2 OriginInPicture = new(0, 40.5f);

    /// <summary>The map's tile half width the model is sized for (it covers the same map pixels at any scale).</summary>
    public const double ModelTileHalfWidthPx = 2.0;

    /// <summary>The maps the game shows the sign on.</summary>
    public static bool ShownOn(NeighbourhoodRegion region) => region is NeighbourhoodRegion.Main or NeighbourhoodRegion.OldTown;

    /// <summary>The model's scale on this map.</summary>
    public static float Scale(Neighbourhood nb) => (float)(ModelTileHalfWidthPx / nb.Settings.TileHalfWidthPx);

    /// <summary>
    /// The ground point (above the water) that the map shows at the sign's foot, so the model covers the picture's
    /// pixels whatever the terrain's height there.
    /// </summary>
    public static Vector3 Origin(Neighbourhood nb)
    {
        var pixel = PictureTopLeft + OriginInPicture;
        float h = 0;
        var g = Vector2.Zero;
        for (int i = 0; i < 12; i++)
        {
            g = nb.Projection.MapToGround(pixel, h);
            float next = MathF.Max(nb.Terrain.Sample(g.X, g.Y), nb.Settings.WaterLevel);
            if (MathF.Abs(next - h) < 1e-3f) break;
            h = next;
        }
        g = nb.Projection.MapToGround(pixel, h);
        return new Vector3(g.X, h, g.Y);
    }
}
