using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Core.Editing;

/// <summary>Full copy of the editable state; cheap enough at map scale (~2 MB) for snapshot-based undo.</summary>
public sealed class NeighbourhoodSnapshot
{
    private readonly float[] _heights;
    private readonly byte[] _splat;
    private readonly bool[] _roads;
    private readonly Decoration[] _decorations;
    private readonly Lot[] _lots;
    private readonly CustomModel[] _models;
    private readonly string[]? _streetNames;

    public NeighbourhoodSnapshot(Neighbourhood nb)
    {
        _heights = nb.Terrain.Raw.ToArray();
        _splat = nb.Materials.Raw.ToArray();
        _roads = nb.Roads.Snapshot();
        _decorations = nb.Decorations.Snapshot();
        _lots = nb.Lots.Select(l => l.Clone()).ToArray();
        _models = nb.CustomModels.Snapshot();
        _streetNames = nb.Settings.StreetNames?.ToArray();
    }

    public void Restore(Neighbourhood nb)
    {
        _heights.CopyTo(nb.Terrain.Raw);
        nb.Terrain.MarkChanged();
        _splat.CopyTo(nb.Materials.Raw);
        nb.Materials.MarkChanged();
        nb.Roads.Restore(_roads);
        nb.Decorations.Restore(_decorations);
        nb.Lots.Clear();
        nb.Lots.AddRange(_lots.Select(l => l.Clone()));
        nb.MarkLotsChanged();
        if (!_models.SequenceEqual(nb.CustomModels.Items)) nb.CustomModels.Restore(_models);
        nb.Settings.StreetNames = _streetNames?.ToList();
    }
}

/// <summary>Undo/redo: call <see cref="Checkpoint"/> before each user action.</summary>
public sealed class History
{
    private readonly Neighbourhood _nb;
    private readonly LinkedList<(string Label, NeighbourhoodSnapshot State)> _undo = new();
    private readonly Stack<(string Label, NeighbourhoodSnapshot State)> _redo = new();
    public int Capacity { get; }

    public History(Neighbourhood nb, int capacity = 40)
    {
        _nb = nb;
        Capacity = capacity;
    }

    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;
    public string? NextUndoLabel => _undo.Last?.Value.Label;

    public void Checkpoint(string label)
    {
        _undo.AddLast((label, new NeighbourhoodSnapshot(_nb)));
        if (_undo.Count > Capacity) _undo.RemoveFirst();
        _redo.Clear();
    }

    public void Undo()
    {
        if (_undo.Last is not { } last) return;
        _undo.RemoveLast();
        _redo.Push((last.Value.Label, new NeighbourhoodSnapshot(_nb)));
        last.Value.State.Restore(_nb);
    }

    public void Redo()
    {
        if (_redo.Count == 0) return;
        var (label, state) = _redo.Pop();
        _undo.AddLast((label, new NeighbourhoodSnapshot(_nb)));
        state.Restore(_nb);
    }
}
