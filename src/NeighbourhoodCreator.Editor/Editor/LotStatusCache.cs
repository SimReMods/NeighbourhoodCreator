using NeighbourhoodCreator.Core.Editing;
using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Editor.Editor;

/// <summary>Validation results for every lot, recomputed only when lots, roads or terrain change.</summary>
public sealed class LotStatusCache
{
    private readonly LotPlacer _placer;
    private readonly Dictionary<Guid, LotPlacement> _results = new();
    private (Neighbourhood?, int, int, int) _key;

    public LotStatusCache(LotPlacer placer) => _placer = placer;

    public LotPlacement Get(Neighbourhood nb, Lot lot)
    {
        var key = (nb, nb.LotsVersion, nb.Roads.Version, nb.Terrain.Version);
        if (key != _key)
        {
            _results.Clear();
            _key = key;
        }
        if (!_results.TryGetValue(lot.Id, out var p))
        {
            p = _placer.Evaluate(nb, lot, lot);
            _results[lot.Id] = p;
        }
        return p;
    }
}
