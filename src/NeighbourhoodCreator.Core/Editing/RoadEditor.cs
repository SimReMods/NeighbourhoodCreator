using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Core.Editing;

/// <summary>Grid-snapped road placement.</summary>
public static class RoadEditor
{
    /// <summary>
    /// Cells of an axis-aligned line from <paramref name="a"/> to <paramref name="b"/>: the dominant axis first,
    /// then the other one (an L shape), so every road stays on the grid.
    /// </summary>
    public static List<(int Cx, int Cy)> LineCells((int Cx, int Cy) a, (int Cx, int Cy) b)
    {
        var cells = new List<(int, int)>();
        int dx = b.Cx - a.Cx, dy = b.Cy - a.Cy;
        bool xFirst = Math.Abs(dx) >= Math.Abs(dy);
        var corner = xFirst ? (b.Cx, a.Cy) : (a.Cx, b.Cy);
        AddStraight(cells, a, corner);
        AddStraight(cells, corner, b);
        return cells.Distinct().ToList();
    }

    private static void AddStraight(List<(int, int)> cells, (int Cx, int Cy) a, (int Cx, int Cy) b)
    {
        int sx = Math.Sign(b.Cx - a.Cx), sy = Math.Sign(b.Cy - a.Cy);
        var c = a;
        cells.Add(c);
        while (c != b)
        {
            c = (c.Cx + sx, c.Cy + sy);
            cells.Add(c);
        }
    }

    /// <summary>Adds or removes road cells. Adding clears decorations on the road and gently levels the ground under it.</summary>
    public static int Apply(Neighbourhood nb, IEnumerable<(int Cx, int Cy)> cells, bool add)
    {
        int changed = 0;
        var list = cells.ToList();
        foreach (var (cx, cy) in list)
        {
            if (add && LotsOverlapCell(nb, cx, cy)) continue;
            if (nb.Roads.Set(cx, cy, add)) changed++;
        }
        if (add && changed > 0)
        {
            foreach (var (cx, cy) in list)
            {
                var r = nb.Roads.CellRect(cx, cy);
                // Props are kept: they are placed one by one, and bridges or cars belong on roads.
                nb.Decorations.RemoveWhere(d => !d.IsProp && r.Inflate(1).Contains(d.X, d.Z));
            }
            LevelUnderRoads(nb, list);
        }
        return changed;
    }

    private static bool LotsOverlapCell(Neighbourhood nb, int cx, int cy)
    {
        var r = nb.Roads.CellRect(cx, cy);
        return nb.Lots.Any(l => l.Buildable.Intersects(r));
    }

    /// <summary>Smooths terrain under the given road cells so the road surface has no bumps (dry land only).</summary>
    public static void LevelUnderRoads(Neighbourhood nb, IEnumerable<(int Cx, int Cy)> cells, int iterations = 4)
    {
        var hf = nb.Terrain;
        var verts = new HashSet<(int, int)>();
        foreach (var (cx, cy) in cells)
        {
            var r = nb.Roads.CellRect(cx, cy).Inflate(1);
            for (int j = (int)(r.Y / hf.Spacing); j <= (int)(r.Bottom / hf.Spacing); j++)
            for (int i = (int)(r.X / hf.Spacing); i <= (int)(r.Right / hf.Spacing); i++)
                if (i >= 0 && j >= 0 && i <= hf.Cells && j <= hf.Cells && hf[i, j] > nb.Settings.WaterLevel + 0.3f)
                    verts.Add((i, j));
        }
        for (int it = 0; it < iterations; it++)
        {
            var next = new Dictionary<(int, int), float>();
            foreach (var (i, j) in verts)
            {
                float s = 0;
                for (int dj = -1; dj <= 1; dj++)
                for (int di = -1; di <= 1; di++) s += hf[i + di, j + dj];
                next[(i, j)] = s / 9;
            }
            foreach (var kv in next) hf[kv.Key.Item1, kv.Key.Item2] = kv.Value;
        }
        hf.MarkChanged();
    }

    /// <summary>
    /// Grades the ground under roads that climb with the land (dry land only): each road comes out level across its
    /// width and eased along its length, and its verges blend into the slopes beside it, as embankments and cuttings.
    /// Unlike <see cref="LevelUnderRoads"/>, which only takes the bumps out, this follows hills of any height.
    /// </summary>
    public static void GradeUnderRoads(Neighbourhood nb, IEnumerable<(int Cx, int Cy)> cells, int passes = 3)
    {
        var hf = nb.Terrain;
        int n = hf.VertexCount;
        var road = new bool[n * n];
        foreach (var (cx, cy) in cells)
        {
            var r = nb.Roads.CellRect(cx, cy);
            for (int j = (int)MathF.Ceiling(r.Y / hf.Spacing); j <= (int)(r.Bottom / hf.Spacing); j++)
            for (int i = (int)MathF.Ceiling(r.X / hf.Spacing); i <= (int)(r.Right / hf.Spacing); i++)
                if (i >= 0 && j >= 0 && i < n && j < n && hf[i, j] > nb.Settings.WaterLevel + 0.3f)
                    road[j * n + i] = true;
        }
        // Averaging over a window as wide as a road cell gives every point across a straight road the same window
        // of road points, so the road comes out level across; repeated, the averages ease the grade along it.
        int reach = Math.Max(2, (int)MathF.Round(nb.Roads.CellSize / hf.Spacing));
        var heights = hf.Raw;
        for (int pass = 0; pass < passes; pass++)
        {
            var (sum, count) = RoadSums(heights, road, n);
            for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
                if (road[j * n + i])
                    heights[j * n + i] = BoxMean(sum, count, n, i, j, reach);
        }
        // Verges: within half a road cell, blend from the road's height (the mean of the road points nearby) into the
        // ground as it was, so the road neither floats nor sinks into the slope.
        int verge = Math.Max(2, reach / 2);
        var distance = DistanceInVertices(road, n);
        var (vergeSum, vergeCount) = RoadSums(heights, road, n);
        for (int j = 0; j < n; j++)
        for (int i = 0; i < n; i++)
        {
            float d = distance[j * n + i];
            if (d <= 0 || d >= verge) continue;
            float roadHeight = BoxMean(vergeSum, vergeCount, n, i, j, (int)MathF.Ceiling(d) + 1);
            heights[j * n + i] = MathX.Lerp(roadHeight, heights[j * n + i], MathX.SmoothStep(0, verge, d));
        }
        hf.MarkChanged();
    }

    /// <summary>Summed-area tables of road heights and of road points (one row and column of padding).</summary>
    private static (double[] Sum, int[] Count) RoadSums(Span<float> heights, bool[] road, int n)
    {
        int m = n + 1;
        var sum = new double[m * m];
        var count = new int[m * m];
        for (int j = 0; j < n; j++)
        for (int i = 0; i < n; i++)
        {
            bool on = road[j * n + i];
            int k = (j + 1) * m + i + 1;
            sum[k] = (on ? heights[j * n + i] : 0) + sum[k - 1] + sum[k - m] - sum[k - m - 1];
            count[k] = (on ? 1 : 0) + count[k - 1] + count[k - m] - count[k - m - 1];
        }
        return (sum, count);
    }

    private static float BoxMean(double[] sum, int[] count, int n, int i, int j, int r)
    {
        int m = n + 1;
        int x0 = Math.Max(0, i - r), y0 = Math.Max(0, j - r), x1 = Math.Min(n, i + r + 1), y1 = Math.Min(n, j + r + 1);
        int c = count[y1 * m + x1] - count[y0 * m + x1] - count[y1 * m + x0] + count[y0 * m + x0];
        double s = sum[y1 * m + x1] - sum[y0 * m + x1] - sum[y1 * m + x0] + sum[y0 * m + x0];
        return c == 0 ? float.NaN : (float)(s / c);
    }

    /// <summary>Two-pass chamfer distance (in vertices) from each vertex to the nearest road point; 0 on the road.</summary>
    private static float[] DistanceInVertices(bool[] road, int n)
    {
        var d = new float[n * n];
        for (int k = 0; k < d.Length; k++) d[k] = road[k] ? 0 : 1e6f;
        const float D1 = 1, D2 = 1.4142f;
        for (int j = 0; j < n; j++)
        for (int i = 0; i < n; i++)
        {
            ref float v = ref d[j * n + i];
            if (i > 0) v = MathF.Min(v, d[j * n + i - 1] + D1);
            if (j > 0) v = MathF.Min(v, d[(j - 1) * n + i] + D1);
            if (i > 0 && j > 0) v = MathF.Min(v, d[(j - 1) * n + i - 1] + D2);
            if (i < n - 1 && j > 0) v = MathF.Min(v, d[(j - 1) * n + i + 1] + D2);
        }
        for (int j = n - 1; j >= 0; j--)
        for (int i = n - 1; i >= 0; i--)
        {
            ref float v = ref d[j * n + i];
            if (i < n - 1) v = MathF.Min(v, d[j * n + i + 1] + D1);
            if (j < n - 1) v = MathF.Min(v, d[(j + 1) * n + i] + D1);
            if (i < n - 1 && j < n - 1) v = MathF.Min(v, d[(j + 1) * n + i + 1] + D2);
            if (i > 0 && j < n - 1) v = MathF.Min(v, d[(j + 1) * n + i - 1] + D2);
        }
        return d;
    }
}
