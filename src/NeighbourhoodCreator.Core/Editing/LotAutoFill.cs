using System.Numerics;
using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Core.Editing;

/// <summary>Greedily assigns lots along every road frontage that has room, using free house ids.</summary>
public static class LotAutoFill
{
    /// <param name="sizes">Preferred sizes, tried largest first at each spot.</param>
    /// <param name="maxLots">Stop after this many new lots.</param>
    /// <param name="allowWarnings">Accept placements with warnings (e.g. thumbnails touching).</param>
    public static List<Lot> Fill(Neighbourhood nb, LotPlacer placer, IReadOnlyList<int> sizes, LotKind kind = LotKind.Residential,
        int maxLots = int.MaxValue, bool allowWarnings = false)
    {
        var added = new List<Lot>();
        var roads = nb.Roads;
        int cs = roads.CellSize;
        foreach (var (cx, cy) in roads.Cells().OrderBy(c => c.Cy).ThenBy(c => c.Cx).ToList())
        {
            var cell = roads.CellRect(cx, cy);
            // Probe on both sides of the cell, a lot-depth away from the road.
            foreach (var probe in new[]
                     {
                         new Vector2(cell.X + cell.Width / 2f, cell.Bottom + 20), new Vector2(cell.X + cell.Width / 2f, cell.Y - 20),
                         new Vector2(cell.Right + 20, cell.Y + cell.Height / 2f), new Vector2(cell.X - 20, cell.Y + cell.Height / 2f),
                     })
            {
                if (added.Count >= maxLots) return added;
                foreach (int size in sizes.OrderByDescending(s => s))
                {
                    var id = HouseIdPool.NextFree(nb.Lots, nb.Settings.Region);
                    if (id is null) return added;
                    var lot = RegionInfo.NewLot(nb.Settings.Region, id.Value, size, kind);
                    var p = placer.Snap(nb, probe, lot, searchRadius: cs * 2.5f);
                    if (p is null || !p.IsValid || (!allowWarnings && p.Issues.Count > 0)) continue;
                    LotPlacer.Commit(nb, p, lot);
                    added.Add(lot);
                    break;
                }
            }
        }
        return added;
    }
}
