using NeighbourhoodCreator.Editor.Rendering;
using NeighbourhoodCreator.Core.Editing;
using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Editor.Tools;

/// <summary>
/// The props a lot's thumbnail will partly cover in the game (<see cref="PropThumbnailConflicts"/>), recomputed only
/// when props, lots or the terrain change.
/// </summary>
public sealed class PropConflictCache
{
    private Neighbourhood? _nb;
    private int _decorations = -1, _lots = -1, _terrain = -1;
    private Dictionary<int, List<PropConflict>> _byProp = new();

    /// <summary>Prop index → the lots whose thumbnails cover it (wholly or in part).</summary>
    public IReadOnlyDictionary<int, List<PropConflict>> Get(Neighbourhood nb)
    {
        if (!ReferenceEquals(nb, _nb) || nb.Decorations.Version != _decorations || nb.LotsVersion != _lots || nb.Terrain.Version != _terrain)
        {
            (_nb, _decorations, _lots, _terrain) = (nb, nb.Decorations.Version, nb.LotsVersion, nb.Terrain.Version);
            _byProp = PropThumbnailConflicts.Find(nb, MapPropModels.Heights)
                .GroupBy(c => c.PropIndex).ToDictionary(g => g.Key, g => g.ToList());
        }
        return _byProp;
    }

    /// <summary>Red boxes around every prop that will be cut off.</summary>
    public void DrawAll(ToolContext c, int skip = -1)
    {
        foreach (var i in Get(c.Nb).Keys)
            if (i != skip && i < c.Nb.Decorations.Items.Count)
                PropInspector.DrawBox(c, c.Nb.Decorations.Items[i], UI.Theme.SimsPalette.Bad with { W = 0.9f });
    }
}
