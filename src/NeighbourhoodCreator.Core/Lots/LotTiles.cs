namespace NeighbourhoodCreator.Core.Lots;

/// <summary>Which edge of the lot's tile grid (lot-local = game world tile coords) the 11-deep road strip runs along.
/// At view rotation 0: MinX = upper-left side, MinY = upper-right, MaxX = lower-right, MaxY = lower-left.</summary>
public enum LotRoadEdge { MinX, MaxX, MinY, MaxY }

/// <summary>Inclusive tile rectangle in lot-local (game world) coordinates.</summary>
public readonly record struct TileRect(int X0, int Y0, int X1, int Y1)
{
    public int Width => X1 - X0 + 1;   // along x
    public int Depth => Y1 - Y0 + 1;   // along y
    public bool Contains(int x, int y) => x >= X0 && x <= X1 && y >= Y0 && y <= Y1;
    public void Deconstruct(out int x0, out int y0, out int x1, out int y1) { x0 = X0; y0 = Y0; x1 = X1; y1 = Y1; }
}

/// <summary>
/// The 11-row road strip every lot has along a road edge, counted from the edge (p): 0 outer edge row, 1 grass,
/// 2..8 road, 9 grass curb, 10 sidewalk; 11 is the first row of the lot behind it.
/// </summary>
internal static class RoadProfile
{
    public const int RowFirstLotTile = 11;
}

/// <summary>A road-relative frame on the lot: a = along the road edge, p = depth from it (0 = the outer edge row).</summary>
internal readonly struct LotFrame(int size, LotRoadEdge edge)
{
    public int Size { get; } = size;
    public LotRoadEdge Edge { get; } = edge;

    public (int A, int P) FromWorld(int x, int y) => Edge switch
    {
        LotRoadEdge.MinY => (x, y),
        LotRoadEdge.MaxY => (x, Size - 1 - y),
        LotRoadEdge.MinX => (y, x),
        _ => (y, Size - 1 - x),
    };

    public int Depth(int x, int y) => FromWorld(x, y).P;
}

/// <summary>The road strips of a lot, the primary first.</summary>
internal sealed class RoadLayout
{
    public RoadLayout(int size, IReadOnlyList<LotRoadEdge> roadEdges)
    {
        if (roadEdges.Count == 0) throw new ArgumentException("a lot needs at least one road edge", nameof(roadEdges));
        Size = size;
        Strips = [.. roadEdges.Select(e => new LotFrame(size, e))];
    }

    public int Size { get; }

    /// <summary>One frame per road edge, the primary road first.</summary>
    public IReadOnlyList<LotFrame> Strips { get; }

    public bool IsInside(int x, int y) => x >= 0 && y >= 0 && x < Size && y < Size;
}
