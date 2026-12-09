namespace NeighbourhoodCreator.Editor.Tools;

/// <summary>Owns the tool instances and which one is active.</summary>
public sealed class ToolManager
{
    public IReadOnlyList<ITool> Tools { get; }
    public ITool Active { get; private set; }

    public ToolManager()
    {
        Tools = [new HandTool(), new LotTool(), new RoadTool(), new SculptTool(), new PaintTool(), new RiverTool(), new DecorationTool(), new PropsTool()];
        Active = Tools[0];
    }

    public void Activate(ITool tool, ToolContext c)
    {
        if (ReferenceEquals(tool, Active)) return;
        Active.Deactivate(c);
        Active = tool;
    }

    public T Get<T>() where T : ITool => Tools.OfType<T>().First();
}
