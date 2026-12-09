using System.Numerics;
using Hexa.NET.ImGui;
using static NeighbourhoodCreator.Editor.UI.Theme.SimsPalette;

namespace NeighbourhoodCreator.Editor.UI.Theme;

/// <summary>Custom-drawn widgets in the game's style.</summary>
public static class SimsWidgets
{
    /// <summary>
    /// The round neighbourhood-screen button: deep blue disc, light ring (cyan when hovered or selected), white glyph.
    /// <paramref name="center"/> is in screen coordinates; the button is laid out at that position in the current window.
    /// </summary>
    public static bool RoundButton(string id, Icon icon, Vector2 center, float radius, bool selected, string tooltip, bool enabled = true)
    {
        var cursor = ImGui.GetCursorScreenPos();
        ImGui.SetCursorScreenPos(center - new Vector2(radius));
        bool clicked = ImGui.InvisibleButton(id, new Vector2(radius * 2)) && enabled;
        bool hovered = ImGui.IsItemHovered() && enabled;
        bool held = ImGui.IsItemActive() && enabled;
        ImGui.SetCursorScreenPos(cursor);

        var dl = ImGui.GetWindowDrawList();
        DrawRoundButton(dl, icon, center, radius, selected, hovered, held, enabled);
        if (ImGui.IsItemHovered() && tooltip.Length > 0) Tooltip(tooltip);
        return clicked;
    }

    public static void DrawRoundButton(ImDrawListPtr dl, Icon icon, Vector2 center, float radius, bool selected, bool hovered, bool held, bool enabled)
    {
        var c = held ? center + new Vector2(0, 1) : center;
        float ring = MathF.Max(2.5f, radius * 0.12f);
        dl.AddCircleFilled(c + new Vector2(0, 2), radius + 1.5f, U32(DeepNavy, 0.7f), 48);
        dl.AddCircleFilled(c, radius + 1, U32(RimDark), 48);
        var ringColor = !enabled ? Disabled : selected || hovered ? Cyan : Ring;
        dl.AddCircleFilled(c, radius, U32(ringColor), 48);
        float inner = radius - ring;
        dl.AddCircleFilled(c, inner, U32(held ? ButtonFillDark : ButtonFill), 48);
        // soft vignette towards the edge and a glossy highlight top-left
        dl.AddCircle(c, inner - 1.5f, U32(ButtonFillDark, 0.6f), 48, 3);
        dl.PathArcTo(c, inner - 3, MathF.PI * 1.05f, MathF.PI * 1.55f, 16);
        dl.PathStroke(U32(new Vector4(1, 1, 1, 0.28f)), ImDrawFlags.None, MathF.Max(1.5f, radius * 0.08f));

        var glyph = !enabled ? Disabled : selected ? Vector4.Lerp(Text, Cyan, 0.55f) : hovered ? Vector4.Lerp(Text, Cyan, 0.35f) : Text;
        Icons.Draw(dl, icon, c, inner * 0.6f, U32(glyph), U32(held ? ButtonFillDark : ButtonFill));
    }

    /// <summary>Horizontal lavender → navy gradient over a rectangle with optional rounded corners.</summary>
    public static void GradientPanel(ImDrawListPtr dl, Vector2 min, Vector2 max, float rounding, ImDrawFlags corners, float lavenderShare = 0.4f)
    {
        // Rounded background in the dominant navy, then the gradient strips clipped to the inner area.
        dl.AddRectFilled(min + new Vector2(0, 3), max + new Vector2(0, 3), U32(DeepNavy, 0.6f), rounding, corners);
        dl.AddRectFilled(min, max, U32(Navy), rounding, corners);
        float w = max.X - min.X;
        float split = min.X + w * lavenderShare;
        float r = rounding;
        // Lavender part, inset by the corner radius so the rounded corner stays clean.
        dl.AddRectFilled(min, new Vector2(min.X + r + 1, max.Y), U32(Lavender), rounding, corners & (ImDrawFlags.RoundCornersTopLeft | ImDrawFlags.RoundCornersBottomLeft));
        dl.AddRectFilledMultiColor(new Vector2(min.X + r, min.Y), new Vector2(min.X + r + (split - min.X - r) * 0.35f, max.Y),
            U32(Lavender), U32(Periwinkle), U32(Periwinkle), U32(Lavender));
        dl.AddRectFilledMultiColor(new Vector2(min.X + r + (split - min.X - r) * 0.35f - 0.5f, min.Y), new Vector2(split, max.Y),
            U32(Periwinkle), U32(Navy), U32(Navy), U32(Periwinkle));
        // Fine noise-like texture lines and the highlight edge.
        dl.AddLine(new Vector2(min.X + r * 0.6f, min.Y + 1.5f), new Vector2(max.X - r * 0.6f, min.Y + 1.5f), U32(Highlight, 0.65f), 1.5f);
        dl.AddRect(min, max, U32(NavyEdge), rounding, corners, 1.5f);
    }

    /// <summary>The banner gradient (lighter at the left, navy at the right).</summary>
    public static void BannerGradient(ImDrawListPtr dl, Vector2 min, Vector2 max, float rounding)
    {
        dl.AddRectFilled(min + new Vector2(0, 3), max + new Vector2(0, 3), U32(DeepNavy, 0.6f), rounding);
        dl.AddRectFilled(min, max, U32(Navy), rounding);
        float x0 = min.X + rounding, x1 = max.X - rounding, mid = (x0 + x1) / 2;
        dl.AddRectFilled(min, new Vector2(x0 + 1, max.Y), U32(BannerLeft), rounding, ImDrawFlags.RoundCornersLeft);
        dl.AddRectFilledMultiColor(new Vector2(x0, min.Y), new Vector2(mid, max.Y), U32(BannerLeft), U32(BannerMid), U32(BannerMid), U32(BannerLeft));
        dl.AddRectFilledMultiColor(new Vector2(mid - 0.5f, min.Y), new Vector2(x1, max.Y), U32(BannerMid), U32(Navy), U32(Navy), U32(BannerMid));
        dl.AddLine(new Vector2(min.X + rounding * 0.5f, min.Y + 2), new Vector2(max.X - rounding * 0.5f, min.Y + 2), U32(Highlight, 0.7f), 1.5f);
        dl.AddRect(min, max, U32(NavyEdge), rounding, ImDrawFlags.None, 1.5f);
    }

    /// <summary>Text with the game's soft dark drop shadow.</summary>
    public static void ShadowText(ImDrawListPtr dl, ImFontPtr font, float size, Vector2 pos, Vector4 color, string text)
    {
        ImGui.AddText(dl, font, size, pos + new Vector2(1.5f, 1.5f), U32(Shadow), text);
        ImGui.AddText(dl, font, size, pos, U32(color), text);
    }

    /// <summary>Section heading inside a panel: bold yellow text.</summary>
    public static void Header(string text)
    {
        SimsFonts.Push(SimsFonts.Bold);
        ImGui.PushStyleColor(ImGuiCol.Text, Title);
        ImGui.TextUnformatted(text);
        ImGui.PopStyleColor();
        ImGui.PopFont();
    }

    public static void Tooltip(string text)
    {
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(10, 6));
        ImGui.BeginTooltip();
        ImGui.PushTextWrapPos(320);
        ImGui.TextUnformatted(text);
        ImGui.PopTextWrapPos();
        ImGui.EndTooltip();
        ImGui.PopStyleVar();
    }

    /// <summary>A toggle drawn as a pill button, highlighted when on (the game's option buttons).</summary>
    public static bool Toggle(string label, bool on, Vector2 size = default)
    {
        if (on)
        {
            ImGui.PushStyleColor(ImGuiCol.Button, Vector4.Lerp(Pill, Cyan, 0.55f));
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered, Vector4.Lerp(Pill, Cyan, 0.7f));
            ImGui.PushStyleColor(ImGuiCol.Text, DeepNavy);
        }
        bool clicked = ImGui.Button(label, size);
        if (on) ImGui.PopStyleColor(3);
        return clicked;
    }

    /// <summary>Lays out its body as equal columns that fill a horizontal panel (widgets take 65% of a column, labels the rest).</summary>
    public static bool BeginColumns(string id, int count) =>
        ImGui.BeginTable(id, count, ImGuiTableFlags.SizingStretchSame | ImGuiTableFlags.BordersInnerV);

    /// <summary>Columns sharing the width in proportion to <paramref name="weights"/>.</summary>
    public static bool BeginColumns(string id, IReadOnlyList<float> weights)
    {
        if (!ImGui.BeginTable(id, weights.Count, ImGuiTableFlags.SizingStretchProp | ImGuiTableFlags.BordersInnerV)) return false;
        for (int i = 0; i < weights.Count; i++) ImGui.TableSetupColumn($"##c{i}", ImGuiTableColumnFlags.WidthStretch, weights[i]);
        return true;
    }

    public static void NextColumn() => ImGui.TableNextColumn();

    public static void EndColumns() => ImGui.EndTable();
}
