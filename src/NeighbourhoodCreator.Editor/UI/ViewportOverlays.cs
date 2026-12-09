using System.Numerics;
using Hexa.NET.ImGui;
using NeighbourhoodCreator.Editor.Cameras;
using NeighbourhoodCreator.Editor.Tools;
using NeighbourhoodCreator.Editor.UI.Theme;
using NeighbourhoodCreator.Core.Geometry;
using static NeighbourhoodCreator.Editor.UI.Theme.SimsPalette;

namespace NeighbourhoodCreator.Editor.UI;

/// <summary>2D overlays over the 3D view: the dimmed area outside the game's 800x600 map, thumbnail rectangles and lot tags.</summary>
public sealed class ViewportOverlays
{
    private readonly ViewOptions _view;

    public ViewportOverlays(ViewOptions view) => _view = view;

    public void Draw(ToolContext c, ICamera camera, Vector2 window, Matrix4x4 vp)
    {
        var dl = ImGui.GetBackgroundDrawList();
        var nb = c.Nb;
        bool map = camera is MapCamera;
        Vector2? Map(Vector2 px)
        {
            // Map pixels are positions on the screen plane: unproject at height 0 through the map projection.
            var g = nb.Projection.MapToGround(px, 0);
            return CameraMath.WorldToScreen(vp, new Vector3(g.X, 0, g.Y), window);
        }

        if (_view.ShowMapFrame && map && Map(Vector2.Zero) is { } p0 &&
            Map(new Vector2(MapProjection.MapWidth, MapProjection.MapHeight)) is { } p1)
        {
            uint dim = U32(DeepNavy, 0.5f);
            dl.AddRectFilled(Vector2.Zero, new Vector2(window.X, p0.Y), dim);
            dl.AddRectFilled(new Vector2(0, p1.Y), window, dim);
            dl.AddRectFilled(new Vector2(0, p0.Y), new Vector2(p0.X, p1.Y), dim);
            dl.AddRectFilled(new Vector2(p1.X, p0.Y), new Vector2(window.X, p1.Y), dim);
            dl.AddRect(p0, p1, U32(Highlight, 0.9f), 0, ImDrawFlags.None, 1.5f);
        }

        if (!_view.ShowLots) return;
        foreach (var lot in nb.Lots)
        {
            var st = c.LotStatus.Get(nb, lot);
            var col = LotVisuals.StatusColor(st);
            bool selected = c.Selection.LotId == lot.Id;
            if (_view.ShowThumbnailRects && map && Map(new Vector2(st.MapRect.X, st.MapRect.Y)) is { } a &&
                Map(new Vector2(st.MapRect.Right, st.MapRect.Bottom)) is { } b)
                dl.AddRect(a, b, U32(col, selected ? 0.9f : 0.5f));

            var e = lot.Editable;
            var center = new Vector3(e.X + e.Width / 2f, st.GroundHeight, e.Y + e.Height / 2f);
            if (CameraMath.WorldToScreen(vp, center, window) is not { } sc) continue;
            string label = selected ? $"{lot.HouseId}  {lot.Name}" : $"{lot.HouseId}";
            var font = SimsFonts.Bold;
            float size = SimsFonts.LabelSize;
            SimsFonts.Push(font);
            var ts = ImGui.CalcTextSize(label) * size / ImGui.GetFontSize();
            ImGui.PopFont();
            var pad = new Vector2(7, 2);
            var min = sc - ts / 2 - pad;
            var max = sc + ts / 2 + pad;
            dl.AddRectFilled(min + new Vector2(0, 2), max + new Vector2(0, 2), U32(DeepNavy, 0.5f), 10);
            dl.AddRectFilled(min, max, U32(selected ? Pill : Navy, 0.88f), 10);
            dl.AddRect(min, max, U32(selected ? Cyan : col, 0.95f), 10, ImDrawFlags.None, selected ? 2 : 1.5f);
            ImGui.AddText(dl, font, size, sc - ts / 2, U32(Text), label);
        }
    }
}
