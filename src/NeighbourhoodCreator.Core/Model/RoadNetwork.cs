using NeighbourhoodCreator.Core.Geometry;

namespace NeighbourhoodCreator.Core.Model;

[Flags]
public enum RoadLinks : byte
{
    None = 0,
    MinX = 1,   // neighbour at (cx - 1, cy)
    MaxX = 2,   // neighbour at (cx + 1, cy)
    MinY = 4,   // neighbour at (cx, cy - 1)
    MaxY = 8,   // neighbour at (cx, cy + 1)
}

/// <summary>
/// Roads live on a coarse grid of cells, normally squares <see cref="CellSize"/> tiles wide.
/// A cell is either road or not; rendering derives straight/corner/junction pieces from neighbours.
/// The grid lines may be moved off the regular spacing (<see cref="SetLines"/>): the game's own maps have their lots
/// (and the roads under their road strips) placed by hand, not on one 11-tile lattice, so a recreated map puts each
/// road's row or column of cells exactly under the lots' strips and lets the cells between them take up the slack.
/// </summary>
public sealed class RoadNetwork
{
    public int CellSize { get; }
    public int GridSize { get; }
    private readonly bool[] _cells;
    private int[] _linesX, _linesY;

    public int Version { get; private set; }

    public RoadNetwork(int gridSize, int cellSize)
    {
        GridSize = gridSize;
        CellSize = cellSize;
        _cells = new bool[gridSize * gridSize];
        _linesX = RegularLines(gridSize, cellSize);
        _linesY = RegularLines(gridSize, cellSize);
    }

    private static int[] RegularLines(int gridSize, int cellSize) => [.. Enumerable.Range(0, gridSize + 1).Select(i => i * cellSize)];

    /// <summary>World x (tiles) of the grid's column boundaries: column cx spans [LinesX[cx], LinesX[cx + 1]).</summary>
    public IReadOnlyList<int> LinesX => _linesX;

    /// <summary>World z (tiles) of the grid's row boundaries.</summary>
    public IReadOnlyList<int> LinesY => _linesY;

    /// <summary>The grid lines are the regular <see cref="CellSize"/> spacing from the world origin.</summary>
    public bool IsRegular { get; private set; } = true;

    /// <summary>Moves the grid lines (<see cref="GridSize"/> + 1 per axis, strictly increasing).</summary>
    public void SetLines(int[] xs, int[] ys)
    {
        static void Check(int[] lines, int count, string name)
        {
            if (lines.Length != count) throw new ArgumentException($"{name}: {count} grid lines expected, got {lines.Length}.", name);
            for (int i = 1; i < lines.Length; i++)
                if (lines[i] <= lines[i - 1]) throw new ArgumentException($"{name}: grid lines must increase ({lines[i - 1]}, {lines[i]}).", name);
        }
        Check(xs, GridSize + 1, nameof(xs));
        Check(ys, GridSize + 1, nameof(ys));
        _linesX = [.. xs];
        _linesY = [.. ys];
        var regular = RegularLines(GridSize, CellSize);
        IsRegular = xs.SequenceEqual(regular) && ys.SequenceEqual(regular);
        Version++;
    }

    /// <summary>Grid line <paramref name="i"/> of <paramref name="lines"/>; past the grid's ends the regular spacing continues.</summary>
    private int Line(int[] lines, int i) =>
        i < 0 ? lines[0] + i * CellSize : i > GridSize ? lines[GridSize] + (i - GridSize) * CellSize : lines[i];

    /// <summary>Index of the cell (column or row) containing world coordinate <paramref name="v"/>.</summary>
    private int Index(int[] lines, float v)
    {
        if (v < lines[0]) return (int)MathF.Floor((v - lines[0]) / CellSize);
        if (v >= lines[GridSize]) return GridSize + (int)MathF.Floor((v - lines[GridSize]) / CellSize);
        int lo = 0, hi = GridSize;   // lines[lo] <= v < lines[hi]
        while (hi - lo > 1)
        {
            int mid = (lo + hi) / 2;
            if (lines[mid] <= v) lo = mid; else hi = mid;
        }
        return lo;
    }

    public bool InBounds(int cx, int cy) => cx >= 0 && cy >= 0 && cx < GridSize && cy < GridSize;

    public bool IsRoad(int cx, int cy) => InBounds(cx, cy) && _cells[cy * GridSize + cx];

    public bool Set(int cx, int cy, bool road)
    {
        if (!InBounds(cx, cy) || _cells[cy * GridSize + cx] == road) return false;
        _cells[cy * GridSize + cx] = road;
        Version++;
        return true;
    }

    public void MarkChanged() => Version++;

    public IEnumerable<(int Cx, int Cy)> Cells()
    {
        for (int cy = 0; cy < GridSize; cy++)
            for (int cx = 0; cx < GridSize; cx++)
                if (_cells[cy * GridSize + cx]) yield return (cx, cy);
    }

    public RoadLinks Links(int cx, int cy)
    {
        var l = RoadLinks.None;
        if (IsRoad(cx - 1, cy)) l |= RoadLinks.MinX;
        if (IsRoad(cx + 1, cy)) l |= RoadLinks.MaxX;
        if (IsRoad(cx, cy - 1)) l |= RoadLinks.MinY;
        if (IsRoad(cx, cy + 1)) l |= RoadLinks.MaxY;
        return l;
    }

    public RectI CellRect(int cx, int cy)
    {
        int x = Line(_linesX, cx), y = Line(_linesY, cy);
        return new RectI(x, y, Line(_linesX, cx + 1) - x, Line(_linesY, cy + 1) - y);
    }

    public (int Cx, int Cy) CellAt(float x, float z) => (Index(_linesX, x), Index(_linesY, z));

    public bool IsRoadAt(float x, float z)
    {
        var (cx, cy) = CellAt(x, z);
        return IsRoad(cx, cy);
    }

    /// <summary>
    /// Tiles of grass between a road cell's edge and its asphalt (the home maps' road is ~7.5 tiles wide in its
    /// 11-tile cell): what a neighbouring lot's editable area may reach into, as the game's own lots do.
    /// </summary>
    public const int Verge = 2;

    /// <summary>True when any road cell, shrunk by <paramref name="inset"/> tiles on every side, overlaps the tile rectangle.</summary>
    public bool Overlaps(RectI r, int inset = 0)
    {
        var (cx0, cy0) = CellAt(r.X, r.Y);
        var (cx1, cy1) = CellAt(r.Right - 1, r.Bottom - 1);
        for (int cy = cy0; cy <= cy1; cy++)
            for (int cx = cx0; cx <= cx1; cx++)
                if (IsRoad(cx, cy) && CellRect(cx, cy).Inflate(-inset).Intersects(r)) return true;
        return false;
    }

    public bool[] Snapshot() => (bool[])_cells.Clone();

    public void Restore(bool[] cells)
    {
        Array.Copy(cells, _cells, _cells.Length);
        Version++;
    }
}
