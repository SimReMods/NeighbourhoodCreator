using System.Numerics;
using Hexa.NET.ImGui;
using static NeighbourhoodCreator.Editor.UI.Theme.SimsPalette;

namespace NeighbourhoodCreator.Editor.UI.Theme;

/// <summary>Reskins ImGui's stock widgets: navy frames, blue pill buttons, cyan accents, rounded everything.</summary>
public static class SimsStyle
{
    public static void Apply()
    {
        var s = ImGui.GetStyle();
        s.WindowRounding = 14;
        s.ChildRounding = 10;
        s.FrameRounding = 9;
        s.PopupRounding = 12;
        s.GrabRounding = 9;
        s.TabRounding = 9;
        s.ScrollbarRounding = 9;
        s.WindowBorderSize = 2;
        s.PopupBorderSize = 2;
        s.FrameBorderSize = 1;
        s.ChildBorderSize = 1;
        s.WindowPadding = new Vector2(14, 12);
        s.FramePadding = new Vector2(9, 4);
        s.ItemSpacing = new Vector2(8, 6);
        s.ItemInnerSpacing = new Vector2(6, 4);
        s.GrabMinSize = 14;
        s.ScrollbarSize = 14;
        s.SeparatorTextBorderSize = 2;
        s.WindowTitleAlign = new Vector2(0.5f, 0.5f);

        void Set(ImGuiCol col, Vector4 v) => s.Colors[(int)col] = v;
        Set(ImGuiCol.Text, Text);
        Set(ImGuiCol.TextDisabled, TextDim);
        Set(ImGuiCol.WindowBg, Navy with { W = 0.97f });
        Set(ImGuiCol.ChildBg, DeepNavy with { W = 0.55f });
        Set(ImGuiCol.PopupBg, NavyEdge with { W = 0.98f });
        Set(ImGuiCol.Border, Lavender);
        Set(ImGuiCol.BorderShadow, Vector4.Zero);
        Set(ImGuiCol.FrameBg, Frame);
        Set(ImGuiCol.FrameBgHovered, Vector4.Lerp(Frame, Pill, 0.45f));
        Set(ImGuiCol.FrameBgActive, Vector4.Lerp(Frame, Pill, 0.7f));
        Set(ImGuiCol.TitleBg, BannerMid);
        Set(ImGuiCol.TitleBgActive, Periwinkle);
        Set(ImGuiCol.TitleBgCollapsed, BannerMid);
        Set(ImGuiCol.MenuBarBg, BannerMid);
        Set(ImGuiCol.ScrollbarBg, DeepNavy with { W = 0.6f });
        Set(ImGuiCol.ScrollbarGrab, Rim);
        Set(ImGuiCol.ScrollbarGrabHovered, Periwinkle);
        Set(ImGuiCol.ScrollbarGrabActive, Cyan);
        Set(ImGuiCol.CheckMark, Cyan);
        Set(ImGuiCol.SliderGrab, PillLight);
        Set(ImGuiCol.SliderGrabActive, Cyan);
        Set(ImGuiCol.Button, Pill);
        Set(ImGuiCol.ButtonHovered, PillHover);
        Set(ImGuiCol.ButtonActive, Vector4.Lerp(PillHover, Cyan, 0.5f));
        Set(ImGuiCol.Header, Pill with { W = 0.8f });
        Set(ImGuiCol.HeaderHovered, PillHover);
        Set(ImGuiCol.HeaderActive, Vector4.Lerp(PillHover, Cyan, 0.4f));
        Set(ImGuiCol.Separator, Rim);
        Set(ImGuiCol.SeparatorHovered, Cyan);
        Set(ImGuiCol.SeparatorActive, Cyan);
        Set(ImGuiCol.ResizeGrip, Rim);
        Set(ImGuiCol.ResizeGripHovered, Cyan);
        Set(ImGuiCol.ResizeGripActive, Cyan);
        Set(ImGuiCol.Tab, Rim);
        Set(ImGuiCol.TabHovered, PillHover);
        Set(ImGuiCol.TabSelected, Pill);
        Set(ImGuiCol.TableHeaderBg, Rim);
        Set(ImGuiCol.TableBorderStrong, FrameBorder);
        Set(ImGuiCol.TableBorderLight, FrameBorder with { W = 0.6f });
        Set(ImGuiCol.TableRowBg, Vector4.Zero);
        Set(ImGuiCol.TableRowBgAlt, Rim with { W = 0.18f });
        Set(ImGuiCol.TextSelectedBg, Cyan with { W = 0.35f });
        Set(ImGuiCol.NavCursor, Cyan);
        Set(ImGuiCol.ModalWindowDimBg, DeepNavy with { W = 0.55f });
    }
}
