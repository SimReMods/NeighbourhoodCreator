using Hexa.NET.ImGui;

namespace NeighbourhoodCreator.Editor.Tools;

/// <summary>
/// Photoshop's brush keys: [ makes the brush smaller, ] larger (in steps of about 15%, repeating while held);
/// with Shift they lower / raise the hardness instead. Read from ImGui, so they work while the cursor is on the map.
/// </summary>
public static class BrushKeys
{
    private const float Step = 1.15f;

    /// <summary>Scales <paramref name="size"/> by the bracket keys (without Shift).</summary>
    public static void Size(ref float size, float min, float max)
    {
        if (ImGui.GetIO().WantTextInput || ImGui.GetIO().KeyShift) return;
        if (ImGui.IsKeyPressed(ImGuiKey.LeftBracket, true)) size = MathF.Max(min, MathF.Min(size / Step, size - 1));
        if (ImGui.IsKeyPressed(ImGuiKey.RightBracket, true)) size = MathF.Min(max, MathF.Max(size * Step, size + 1));
    }

    /// <summary>Shift+[ / Shift+] lower or raise <paramref name="hardness"/> by a tenth.</summary>
    public static void Hardness(ref float hardness, float max)
    {
        if (ImGui.GetIO().WantTextInput || !ImGui.GetIO().KeyShift) return;
        if (ImGui.IsKeyPressed(ImGuiKey.LeftBracket, true)) hardness = MathF.Max(0, hardness - 0.1f);
        if (ImGui.IsKeyPressed(ImGuiKey.RightBracket, true)) hardness = MathF.Min(max, hardness + 0.1f);
    }
}
