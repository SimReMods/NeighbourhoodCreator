using Hexa.NET.ImGui;
using NeighbourhoodCreator.Editor.UI;
using NeighbourhoodCreator.Editor.UI.Theme;
using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Editor.Tools;

/// <summary>
/// The neighbourhood's street names and each lot's pick among them, shown as the game's lot popup shows them
/// ("%s" = the house number).
/// </summary>
public static class StreetNamesEditor
{
    private const string PopupId = "Street names##streetnames";
    // One undo step per visit to the popup, taken at the first change.
    private static bool _editStarted;

    /// <summary>The names lots pick from: the neighbourhood's own, else the game's 11.</summary>
    public static IReadOnlyList<string> Names(Neighbourhood nb) =>
        nb.Settings.StreetNames is { Count: > 0 } n ? n : StreetNamesFile.DefaultStreetNames;

    /// <summary>The lot's street as a dropdown of the names as the game shows them for this lot.</summary>
    public static void LotCombo(ToolContext c, Lot lot)
    {
        var names = Names(c.Nb);
        int current = Math.Clamp(lot.StreetIndex, 1, names.Count);
        if (ImGui.BeginCombo("Street", StreetNamesFile.Display(names[current - 1], lot.HouseId)))
        {
            for (int i = 1; i <= names.Count; i++)
            {
                ImGui.PushID(i);
                if (ImGui.Selectable(StreetNamesFile.Display(names[i - 1], lot.HouseId), i == current) && i != lot.StreetIndex)
                {
                    c.Document.BeginEdit("Change street");
                    lot.StreetIndex = i;
                    c.Nb.MarkLotsChanged();
                }
                ImGui.PopID();
            }
            ImGui.EndCombo();
        }
        ImGui.SameLine();
        EditButton(c, "Edit...##streets");
    }

    /// <summary>A button opening the street names editor.</summary>
    public static void EditButton(ToolContext c, string label = "Street names...")
    {
        if (ImGui.Button(label))
        {
            _editStarted = false;
            ImGui.OpenPopup(PopupId);
        }
        if (ImGui.IsItemHovered()) SimsWidgets.Tooltip("Edit the street names lots pick from.");
        DrawPopup(c);
    }

    private static void Change(ToolContext c, Action<List<string>> edit)
    {
        if (!_editStarted)
        {
            c.Document.BeginEdit("Edit street names");
            _editStarted = true;
        }
        var list = Names(c.Nb).ToList();
        edit(list);
        c.Nb.Settings.StreetNames = list;
        c.Nb.MarkLotsChanged();
    }

    private static void DrawPopup(ToolContext c)
    {
        bool open = true;
        if (!ImGui.BeginPopupModal(PopupId, ref open, ImGuiWindowFlags.AlwaysAutoResize)) return;
        var nb = c.Nb;
        var names = Names(nb);
        UiText.Wrapped("%s is the house number: \"%s Sim Lane\" shows as \"5 Sim Lane\" on house 5. " +
                       "A name without %s shows without the number.");
        if (nb.Settings.StreetNames is not { Count: > 0 })
            ImGui.TextDisabled("Using the game's names.");
        ImGui.Separator();

        int remove = -1, moveUp = -1;
        for (int i = 0; i < names.Count; i++)
        {
            ImGui.PushID(i);
            ImGui.TextDisabled($"{i + 1,2}");
            ImGui.SameLine();
            string name = names[i];
            ImGui.SetNextItemWidth(260);
            if (ImGui.InputText("##name", ref name, StreetNamesFile.MaxNameLength))
            {
                int at = i;
                Change(c, l => l[at] = name);
            }
            ImGui.SameLine();
            int uses = nb.Lots.Count(l => Math.Clamp(l.StreetIndex, 1, names.Count) == i + 1);
            ImGui.TextDisabled(uses == 0 ? "        " : $"{uses} lot{(uses == 1 ? " " : "s")}");
            ImGui.SameLine();
            ImGui.BeginDisabled(i == 0);
            if (ImGui.SmallButton("Up")) moveUp = i;
            ImGui.EndDisabled();
            ImGui.SameLine();
            ImGui.BeginDisabled(names.Count <= 1);
            if (ImGui.SmallButton("Remove")) remove = i;
            ImGui.EndDisabled();
            ImGui.PopID();
        }

        // Lots keep their street when the list is reordered or shortened (their index follows the name).
        if (moveUp > 0)
        {
            Change(c, l => (l[moveUp - 1], l[moveUp]) = (l[moveUp], l[moveUp - 1]));
            foreach (var lot in nb.Lots)
                if (lot.StreetIndex == moveUp + 1) lot.StreetIndex = moveUp;
                else if (lot.StreetIndex == moveUp) lot.StreetIndex = moveUp + 1;
        }
        if (remove >= 0)
        {
            Change(c, l => l.RemoveAt(remove));
            foreach (var lot in nb.Lots)
                if (lot.StreetIndex > remove + 1) lot.StreetIndex--;
                else if (lot.StreetIndex == remove + 1) lot.StreetIndex = Math.Max(1, remove);
        }

        ImGui.Separator();
        if (ImGui.Button("Add street")) Change(c, l => l.Add("%s New Street"));
        ImGui.SameLine();
        ImGui.BeginDisabled(nb.Settings.StreetNames is not { Count: > 0 });
        if (ImGui.Button("Reset to the game's names"))
        {
            Change(c, _ => { });
            nb.Settings.StreetNames = null;
        }
        ImGui.EndDisabled();
        ImGui.SameLine();
        if (ImGui.Button("Close")) ImGui.CloseCurrentPopup();
        ImGui.EndPopup();
    }
}
