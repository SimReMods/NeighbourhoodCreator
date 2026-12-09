using NeighbourhoodCreator.Core.Editing;
using NeighbourhoodCreator.Core.Model;
using NeighbourhoodCreator.Core.Persistence;

namespace NeighbourhoodCreator.Editor.Editor;

/// <summary>The open neighbourhood, its file path, dirty state and undo history.</summary>
public sealed class EditorDocument
{
    public Neighbourhood Neighbourhood { get; private set; }
    public History History { get; private set; }
    public string? FilePath { get; private set; }
    public bool IsDirty { get; private set; }

    /// <summary>Raised when a different neighbourhood is loaded (tools drop per-document state).</summary>
    public event Action? Replaced;

    public EditorDocument(Neighbourhood nb)
    {
        Neighbourhood = nb;
        History = new History(nb);
    }

    public string DisplayName => FilePath is null ? "Untitled" : Path.GetFileName(FilePath);

    public void Replace(Neighbourhood nb, string? path)
    {
        Neighbourhood = nb;
        History = new History(nb);
        FilePath = path;
        IsDirty = false;
        Replaced?.Invoke();
    }

    /// <summary>Records an undo point; call before modifying the neighbourhood.</summary>
    public void BeginEdit(string label)
    {
        History.Checkpoint(label);
        IsDirty = true;
    }

    public void Open(string path) => Replace(NeighbourhoodSerializer.Load(path), path);

    public void Save(string? path = null)
    {
        path ??= FilePath ?? throw new InvalidOperationException("No file path.");
        if (!path.EndsWith(NeighbourhoodSerializer.Extension, StringComparison.OrdinalIgnoreCase)) path += NeighbourhoodSerializer.Extension;
        NeighbourhoodSerializer.Save(Neighbourhood, path);
        FilePath = path;
        IsDirty = false;
    }

    public void Undo()
    {
        History.Undo();
        IsDirty = true;
    }

    public void Redo()
    {
        History.Redo();
        IsDirty = true;
    }
}
