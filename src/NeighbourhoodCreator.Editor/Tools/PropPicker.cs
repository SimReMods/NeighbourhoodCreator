using System.Numerics;
using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Editor.Tools;

/// <summary>
/// The map prop under the cursor, picked on the GPU (<see cref="Rendering.DecorationRenderer.PickProp"/>): exactly
/// what is drawn at that pixel, so a tall prop's roof picks it and the gap under it does not. Remembered while the
/// cursor, the camera and the map stay the same (hover and click ask in the same frame).
/// </summary>
public static class PropPicker
{
    private static (Vector2 Cursor, Matrix4x4 Camera, Neighbourhood Nb, int Decorations, int Terrain)? _key;
    private static int _last = -1;

    public static int IndexAt(ToolContext c)
    {
        if (c.Hit is null) return -1;   // over the UI, or off the map
        var key = (c.Cursor, c.ViewProjection, c.Nb, c.Nb.Decorations.Version, c.Nb.Terrain.Version);
        if (_key == key) return _last;
        _key = key;
        return _last = c.Scene.Decorations.PickProp(c.Nb, c.ViewProjection, c.Viewport, c.Cursor);
    }
}
