namespace NeighbourhoodCreator.Editor.UI;

/// <summary>Commands the UI can trigger; implemented by the application.</summary>
public interface IEditorCommands
{
    /// <summary>An empty, flat map sized and scaled like that region's map in the game.</summary>
    void NewFlat(Core.Model.NeighbourhoodRegion region);
    void NewDemo();
    void Open(string path);
    void Save(string? path);
    void BakeImage(string path);
    /// <summary>The baked 800 x 600 map image, put on the system clipboard.</summary>
    void CopyMapImage();
    void ExportBackground(string directory);
    void Screenshot(string path);

    /// <summary>True while the free-flying perspective camera is active (false: the game's isometric map view).</summary>
    bool FreeCameraActive { get; }
    void ToggleCamera();
    void FrameView();
}
