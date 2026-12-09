using System.Numerics;
using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Core.Lots;

/// <summary>
/// Converts between editor lots (world tiles) and the game's lot-local tiles.
/// At rotation 0 the game's +x runs screen down-right (= world +Z) and +y runs down-left (= world -X), so
/// lot-local tile (gx, gy) of a lot covers world X = TileX + Size - 1 - gy, Z = TileY + gx.
/// </summary>
public static class GameLotMapping
{
    public static LotRoadEdge ToGameEdge(LotEdge e) => e switch
    {
        LotEdge.MinY => LotRoadEdge.MinX,  // upper-left side
        LotEdge.MaxY => LotRoadEdge.MaxX,  // lower-right side
        LotEdge.MaxX => LotRoadEdge.MinY,  // upper-right side
        _ => LotRoadEdge.MaxY,             // lower-left side
    };

    /// <summary>World position of the game's tile corner (gx, gy) of a lot.</summary>
    public static Vector2 CornerToWorld(Lot lot, double gx, double gy) =>
        new((float)(lot.TileX + lot.Size - gy), (float)(lot.TileY + gx));

    /// <summary>The lot's editable area in the game's lot tile coordinates (from <see cref="Lot.Editable"/>, so per-side
    /// margins and lots without a road strip come out as in the editor).</summary>
    public static TileRect Editable(Lot lot)
    {
        var e = lot.Editable;
        return new TileRect(e.Y - lot.TileY, lot.TileX + lot.Size - e.Right, e.Bottom - 1 - lot.TileY, lot.TileX + lot.Size - 1 - e.X);
    }

    /// <summary>Every road edge of the lot in game terms, the primary first.</summary>
    public static IReadOnlyList<LotRoadEdge> RoadEdges(Lot lot) =>
        LotGeometry.RoadEdges(ToGameEdge(lot.RoadEdge), lot.RoadEdges.Skip(1).Select(ToGameEdge));

    /// <summary>Lot-local game tile of the world tile containing (x, z).</summary>
    public static (int X, int Y) WorldToTile(Lot lot, float x, float z) =>
        ((int)MathF.Floor(z) - lot.TileY, lot.TileX + lot.Size - 1 - (int)MathF.Floor(x));

    /// <summary>
    /// The lot's editable tiles (game coordinates) whose centre lies under water on the neighbourhood: drawn rivers and
    /// lakes continue into the lot as the game's water layer.
    /// </summary>
    public static IReadOnlyCollection<(int X, int Y)> WaterTiles(Neighbourhood nb, Lot lot)
    {
        var e = Editable(lot);
        var tiles = new List<(int, int)>();
        for (int x = e.X0; x <= e.X1; x++)
        for (int y = e.Y0; y <= e.Y1; y++)
        {
            var w = CornerToWorld(lot, x + 0.5, y + 0.5);
            if (nb.IsUnderwater(w.X, w.Y)) tiles.Add((x, y));
        }
        return tiles;
    }
}
