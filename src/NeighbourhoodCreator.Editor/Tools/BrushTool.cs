using System.Numerics;
using Hexa.NET.ImGui;
using NeighbourhoodCreator.Editor.UI.Theme;
using NeighbourhoodCreator.Core.Editing;

namespace NeighbourhoodCreator.Editor.Tools;

/// <summary>Base for tools that paint with a circular brush; applies continuously while the button is held.</summary>
public abstract class BrushTool : ITool
{
    protected float Radius = 14;
    protected float Strength = 0.5f;
    protected float Hardness = 0.35f;
    private bool _strokeStarted;

    public abstract string Name { get; }
    public abstract Icon Icon { get; }
    public abstract string Hint { get; }
    protected virtual Vector4 RingColor => new(1, 1, 1, 0.9f);
    protected virtual string UndoLabel => Name;

    protected Brush Brush => new(Radius, Strength, Hardness);

    public virtual void Update(ToolContext c)
    {
        BrushKeys.Size(ref Radius, 2, 120);
        BrushKeys.Hardness(ref Hardness, 0.95f);
        var o = c.Scene.TerrainOverlay;
        o.Brush = c.Hit is { } h ? new Vector4(h.X, h.Z, Radius, 1) : Vector4.Zero;
        o.BrushColor = RingColor;
    }

    public void OnPress(ToolContext c)
    {
        if (c.Ground is null) return;
        c.Document.BeginEdit(UndoLabel);
        _strokeStarted = true;
        BeginStroke(c);
        Apply(c);
    }

    public void OnDrag(ToolContext c)
    {
        if (_strokeStarted && c.Ground is not null) Apply(c);
    }

    public void OnRelease(ToolContext c) => _strokeStarted = false;

    protected virtual void BeginStroke(ToolContext c) { }
    protected abstract void Apply(ToolContext c);

    /// <summary>How many panel columns <see cref="DrawOptions"/> uses (it calls <see cref="SimsWidgets.NextColumn"/> between them).</summary>
    protected virtual int OptionColumns => 1;

    /// <summary>Relative widths of the option columns (null: equal).</summary>
    protected virtual float[]? OptionWeights => null;

    /// <summary>Whether the Brush column is shown (a tool may place single objects in some modes).</summary>
    protected virtual bool ShowsBrush => true;

    public void DrawSettings(ToolContext c)
    {
        var weights = OptionWeights ?? [.. Enumerable.Repeat(1f, OptionColumns)];
        if (!SimsWidgets.BeginColumns(ShowsBrush ? "brushtool" : "brushtool-nobrush", ShowsBrush ? [.. weights, 1f] : weights)) return;
        SimsWidgets.NextColumn();
        DrawOptions(c);
        if (ShowsBrush)
        {
            SimsWidgets.NextColumn();
            SimsWidgets.Header("Brush");
            ImGui.SliderFloat("Radius", ref Radius, 2, 120, "%.0f tiles");
            if (ImGui.IsItemHovered()) UI.Theme.SimsWidgets.Tooltip("[ / ] smaller / larger, Shift+[ / ] softer / harder");
            ImGui.SliderFloat("Strength", ref Strength, 0.02f, 1);
            ImGui.SliderFloat("Hardness", ref Hardness, 0, 0.95f);
        }
        SimsWidgets.EndColumns();
    }

    protected abstract void DrawOptions(ToolContext c);

    public virtual void Deactivate(ToolContext c) => c.Scene.TerrainOverlay.Brush = Vector4.Zero;
}
