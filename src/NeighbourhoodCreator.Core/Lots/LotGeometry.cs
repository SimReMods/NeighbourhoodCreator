namespace NeighbourhoodCreator.Core.Lots;

/// <summary>
/// Lot and thumbnail geometry on the neighbourhood map. Lot-local coordinates are the game's world tile coordinates.
/// At rotation 0 a tile step +x moves (+2,+1) map px, +y moves (-2,+1) map px; tile (0,0) is the top corner. One tile
/// diamond is 4x2 px at the map scale.
/// </summary>
public static class LotGeometry
{
    /// <summary>Half the screen width of one tile diamond on the neighbourhood map.</summary>
    public static double TileHalfWidthPx => 2.0;

    /// <summary>Map thumbnail size of a flat, empty editable area of width x depth tiles: (2(w+d) - 1, w+d).</summary>
    public static (int Width, int Height) ThumbnailSize(int width, int depth) => (2 * (width + depth) - 1, width + depth);

    public static (int Width, int Height) ThumbnailSize(TileRect editable) => ThumbnailSize(editable.Width, editable.Depth);

    /// <summary>All road edges, <paramref name="primary"/> first, duplicates and repeats of the primary dropped.</summary>
    public static IReadOnlyList<LotRoadEdge> RoadEdges(LotRoadEdge primary, IEnumerable<LotRoadEdge>? extra)
    {
        var all = new List<LotRoadEdge> { primary };
        foreach (var e in extra ?? [])
        {
            if (!Enum.IsDefined(e)) throw new ArgumentOutOfRangeException(nameof(extra), e, "unknown road edge");
            if (!all.Contains(e)) all.Add(e);
        }
        return all;
    }

    /// <summary>Centroid tile of the editable area, rounded as the game rounds it for the lot's map position:
    /// (int)(mean + 0.5).</summary>
    public static (int Cx, int Cy) Anchor(TileRect editable) =>
        ((int)((editable.X0 + editable.X1) / 2.0 + 0.5), (int)((editable.Y0 + editable.Y1) / 2.0 + 0.5));

    /// <summary>The lot thumbnail's placement values {centerX, centerY, minAltY, roofDX, roofDY} for a flat editable
    /// area: centerX = 2(cx-cy) + 2(y1+1-x0) - 1, centerY + minAltY = (cx+cy) - (x0+y0); minAltY = 1 as on every
    /// flat lot.</summary>
    public static int[] Thmb(TileRect editable)
    {
        var (cx, cy) = Anchor(editable);
        int centerX = 2 * (cx - cy) + 2 * (editable.Y1 + 1 - editable.X0) - 1;
        const int minAlt = 1;
        int centerY = (cx + cy) - (editable.X0 + editable.Y0) - minAlt;
        return [centerX, centerY, minAlt, 0, 0];
    }

    /// <summary>Map-pixel offset of the thumbnail's top-left corner from the lot's map anchor:
    /// (-thmb[0], -(thmb[1]+thmb[2])).</summary>
    public static (int Dx, int Dy) ThumbnailOffset(IReadOnlyList<int> thmb) => (-thmb[0], -(thmb[1] + thmb[2]));
}
