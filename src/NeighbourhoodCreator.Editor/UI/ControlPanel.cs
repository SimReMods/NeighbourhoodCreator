using System.Numerics;
using Hexa.NET.ImGui;
using NeighbourhoodCreator.Editor.Tools;
using NeighbourhoodCreator.Editor.UI.Theme;
using NeighbourhoodCreator.Core.Model;
using static NeighbourhoodCreator.Editor.UI.Theme.SimsPalette;

namespace NeighbourhoodCreator.Editor.UI;

/// <summary>
/// The live-mode style control panel along the bottom: a round gadget showing the active tool and the tool's options;
/// the cursor position and the last status message sit at the right of the title line.
/// </summary>
public sealed class ControlPanel
{
    public const float Height = 218, Margin = 8;
    private const float GadgetRadius = 70;

    private readonly IEditorCommands _cmd;

    public ControlPanel(IEditorCommands cmd) => _cmd = cmd;

    private string _status = "";
    private DateTime _statusAt;

    /// <summary>The last status message (save, export); shown for a while, then the cursor position again.</summary>
    public string Status
    {
        get => DateTime.UtcNow - _statusAt < TimeSpan.FromSeconds(8) ? _status : "";
        set => (_status, _statusAt) = (value, DateTime.UtcNow);
    }

    public void Draw(ToolContext c, ToolManager tools, Vector2 window)
    {
        var pos = new Vector2(Margin, window.Y - Height - Margin);
        var size = new Vector2(window.X - 2 * Margin, Height);
        ImGui.SetNextWindowPos(pos);
        ImGui.SetNextWindowSize(size);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0);
        ImGui.Begin("##controlpanel", ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoBackground | ImGuiWindowFlags.NoMove |
                                      ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoBringToFrontOnFocus | ImGuiWindowFlags.NoScrollWithMouse);
        ImGui.PopStyleVar(2);

        var dl = ImGui.GetWindowDrawList();
        SimsWidgets.GradientPanel(dl, pos, pos + size, 22, ImDrawFlags.RoundCornersAll, lavenderShare: 0.3f);
        var gadget = pos + new Vector2(GadgetRadius + 16, Height / 2);
        DrawGadget(dl, gadget, tools.Active);

        float left = GadgetRadius * 2 + 40;
        DrawToolArea(c, tools.Active, new Vector2(left, 12), new Vector2(size.X - left - 20, Height - 22));
        ImGui.End();
    }

    /// <summary>The big round gadget (live mode's mode dial) with the game's white toothpick arc around it.</summary>
    private static void DrawGadget(ImDrawListPtr dl, Vector2 c, ITool tool)
    {
        dl.PathArcTo(c, GadgetRadius + 9, MathF.PI * 0.62f, MathF.PI * 1.38f, 32);
        dl.PathStroke(U32(new Vector4(0.95f, 0.96f, 1f, 0.8f)), ImDrawFlags.None, 3);
        SimsWidgets.DrawRoundButton(dl, tool.Icon, c, GadgetRadius, selected: true, hovered: false, held: false, enabled: true);
    }

    private void DrawToolArea(ToolContext c, ITool tool, Vector2 at, Vector2 size)
    {
        ImGui.SetCursorPos(at);
        ImGui.BeginChild("##tool", size, ImGuiChildFlags.None, ImGuiWindowFlags.NoBackground);
        SimsFonts.Push(SimsFonts.Title);
        ImGui.PushStyleColor(ImGuiCol.Text, Title);
        ImGui.TextUnformatted(tool.Name);
        ImGui.PopStyleColor();
        ImGui.PopFont();
        ImGui.SameLine();
        ImGui.SetCursorPosY(ImGui.GetCursorPosY() + 5);
        ImGui.PushStyleColor(ImGuiCol.Text, TextDim);
        ImGui.TextUnformatted(tool.Hint);
        ImGui.PopStyleColor();
        DrawStatus(c, size.X);

        ImGui.BeginChild("##settings", ImGui.GetContentRegionAvail(), ImGuiChildFlags.None,
            ImGuiWindowFlags.NoBackground | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse);
        tool.DrawSettings(c);
        ImGui.EndChild();
        ImGui.EndChild();
    }

    /// <summary>Right end of the title line: the last status message (save, export), else the cursor position.</summary>
    private void DrawStatus(ToolContext c, float width)
    {
        string text;
        Vector4 colour;
        if (Status.Length > 0) (text, colour) = (Status, Status.StartsWith("Error") ? Bad : Good);
        else if (c.Hit is { } h)
        {
            var px = c.Nb.Projection.WorldToMap(h);
            (text, colour) = ($"Tile {h.X:0}, {h.Z:0}   height {h.Y:0.0}   map {px.X:0}, {px.Y:0}", TextDim);
        }
        else return;
        float w = ImGui.CalcTextSize(text).X;
        ImGui.SameLine(MathF.Max(ImGui.GetCursorPosX() + 20, width - w - 8));
        UiText.Colored(colour, text);
    }
}
