using System.Numerics;
using Hexa.NET.ImGui;
using NeighbourhoodCreator.Editor.Rendering;
using NeighbourhoodCreator.Editor.UI.ImGuiBackend;

namespace NeighbourhoodCreator.Editor.UI.Theme;

/// <summary>
/// A catalogue of picture tiles, like the game's buy-mode catalogue: a scrolling grid of rounded cells, each showing
/// an object's picture (from the map's viewing angle), its name under it, and a cyan frame when selected.
/// </summary>
public sealed class ThumbnailGrid
{
    private readonly float _cell;
    private int _index;
    private int _columns;
    private float _startX;

    public ThumbnailGrid(float cell = 66) => _cell = cell;

    /// <summary>Starts a scrolling grid filling the remaining height of the column.</summary>
    public bool Begin(string id)
    {
        float height = MathF.Max(70, ImGui.GetContentRegionAvail().Y - 4);
        bool open = ImGui.BeginChild(id, new Vector2(0, height), ImGuiChildFlags.Borders);
        float spacing = ImGui.GetStyle().ItemSpacing.X;
        _columns = Math.Max(1, (int)((ImGui.GetContentRegionAvail().X + spacing) / (_cell + spacing)));
        _startX = ImGui.GetCursorPosX();
        _index = 0;
        return open;
    }

    public void End() => ImGui.EndChild();

    /// <summary>A small caption across the grid (e.g. a region name), starting a new row.</summary>
    public void Caption(string text)
    {
        if (_index % _columns != 0) ImGui.NewLine();
        ImGui.TextDisabled(text);
        _index = 0;
    }

    /// <summary>One cell; returns true when clicked. <paramref name="picture"/> may be null (shows the name only).</summary>
    public bool Cell(string id, string name, PlantImpostor? picture, bool selected, string tooltip)
    {
        if (_index % _columns != 0) ImGui.SameLine();
        else ImGui.SetCursorPosX(_startX);
        _index++;

        var size = new Vector2(_cell, _cell + ImGui.GetTextLineHeight());
        var min = ImGui.GetCursorScreenPos();
        bool clicked = ImGui.InvisibleButton(id, size);
        bool hovered = ImGui.IsItemHovered();
        var draw = ImGui.GetWindowDrawList();
        var box = min + new Vector2(_cell, _cell);
        var fill = selected ? SimsPalette.PillHover : hovered ? SimsPalette.Rim : SimsPalette.RimDark;
        draw.AddRectFilled(min, box, ImGui.GetColorU32(fill), 8);

        if (picture is not null)
        {
            // Fit the picture into the cell keeping its proportions; GL textures are bottom-up, hence the flipped v.
            float pad = 4, room = _cell - 2 * pad;
            float k = room / MathF.Max(picture.Size.X, picture.Size.Y);
            var wh = picture.Size * k;
            var p0 = min + new Vector2(pad + (room - wh.X) / 2, pad + (room - wh.Y));
            draw.AddImage(ImGuiTextures.Of(picture.Texture), p0, p0 + wh, new Vector2(0, 1), new Vector2(1, 0));
        }
        if (selected) draw.AddRect(min, box, ImGui.GetColorU32(SimsPalette.Cyan), 8, ImDrawFlags.None, 2.5f);
        else if (hovered) draw.AddRect(min, box, ImGui.GetColorU32(SimsPalette.Highlight), 8, ImDrawFlags.None, 1.5f);

        // The name under the cell, cut to fit.
        string label = name;
        while (label.Length > 3 && ImGui.CalcTextSize(label).X > _cell) label = label[..^2] + "…";
        var tw = ImGui.CalcTextSize(label).X;
        draw.AddText(min + new Vector2((_cell - tw) / 2, _cell + 1),
            ImGui.GetColorU32(selected ? SimsPalette.Title : SimsPalette.TextDim), label);
        if (hovered) SimsWidgets.Tooltip(tooltip);
        return clicked;
    }
}
