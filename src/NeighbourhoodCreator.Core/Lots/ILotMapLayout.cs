using System.Numerics;
using NeighbourhoodCreator.Core.Editing;
using NeighbourhoodCreator.Core.Geometry;
using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Core.Lots;

/// <summary>
/// How a lot appears on the 800x600 map: the rectangle its thumbnail covers and the (x, y) anchor the game places
/// it at.
/// </summary>
public interface ILotMapLayout
{
    /// <summary>Map-pixel rectangle of the lot's thumbnail (including headroom reserved for buildings).</summary>
    RectF MapRect(Neighbourhood nb, Lot lot, float groundHeight);

    /// <summary>The lot's "x, y" anchor on the map.</summary>
    (int X, int Y) LotLocation(Neighbourhood nb, Lot lot);
}

/// <summary>
/// The game's rules: the anchor is the ground position of the editable area's centroid tile corner; the thumbnail
/// (only the editable area, 4x2 px tiles) is drawn at the anchor minus its placement offset
/// (<see cref="LotGeometry.ThumbnailOffset"/>).
/// </summary>
public sealed class GameLotMapLayout : ILotMapLayout
{
    /// <summary>Rows reserved above the ground diamond for walls and roofs when checking that a lot fits.</summary>
    public int HeadroomPx { get; init; } = 12;

    public (int X, int Y) LotLocation(Neighbourhood nb, Lot lot) =>
        Anchor(nb, lot, TerrainSculpt.AverageInRect(nb.Terrain, lot.Buildable));

    private static (int X, int Y) Anchor(Neighbourhood nb, Lot lot, float ground)
    {
        var (cx, cy) = LotGeometry.Anchor(GameLotMapping.Editable(lot));
        var w = GameLotMapping.CornerToWorld(lot, cx, cy);
        var p = nb.Projection.WorldToMap(new Vector3(w.X, ground, w.Y));
        return ((int)MathF.Round(p.X), (int)MathF.Round(p.Y));
    }

    public RectF MapRect(Neighbourhood nb, Lot lot, float groundHeight)
    {
        var editable = GameLotMapping.Editable(lot);
        var (x, y) = Anchor(nb, lot, groundHeight);
        var (dx, dy) = LotGeometry.ThumbnailOffset(LotGeometry.Thmb(editable));
        var (w, h) = LotGeometry.ThumbnailSize(editable);
        // Thumbnails are cut at the home maps' scale; the expansion maps show them at twice the size (8 px/tile).
        float k = (float)(nb.Settings.TileHalfWidthPx / LotGeometry.TileHalfWidthPx);
        return new RectF(x + dx * k, y + dy * k - HeadroomPx * k, w * k, (h + HeadroomPx) * k);
    }
}
