using System.Numerics;
using Hexa.NET.ImGui;

namespace NeighbourhoodCreator.Editor.UI;

/// <summary>Text helpers that never interpret '%' as a format specifier.</summary>
public static class UiText
{
    public static void Colored(Vector4 color, string text)
    {
        ImGui.PushStyleColor(ImGuiCol.Text, color);
        ImGui.TextUnformatted(text);
        ImGui.PopStyleColor();
    }

    public static void Wrapped(string text)
    {
        ImGui.PushTextWrapPos(0);
        ImGui.TextUnformatted(text);
        ImGui.PopTextWrapPos();
    }
}
