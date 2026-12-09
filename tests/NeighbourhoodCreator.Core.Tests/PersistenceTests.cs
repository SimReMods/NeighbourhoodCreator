using NeighbourhoodCreator.Core.Editing;
using NeighbourhoodCreator.Core.Model;
using NeighbourhoodCreator.Core.Persistence;

namespace NeighbourhoodCreator.Core.Tests;

public class PersistenceTests
{
    [Fact]
    public void SaveLoadRoundTrips()
    {
        var nb = Neighbourhood.CreateFlat();
        TerrainSculpt.Apply(nb.Terrain, SculptMode.Raise, new Brush(20, 1), 300, 300, 1);
        MaterialPainter.Paint(nb.Materials, TerrainMaterial.SnowGrass, new Brush(10, 1), 100, 100, 1);
        RoadEditor.Apply(nb, RoadEditor.LineCells((3, 3), (10, 3)), add: true);
        nb.Decorations.Add(new Decoration(DecorationKind.Conifer, 50, 60, 1.2f, 0.5f, 2));
        nb.Lots.Add(new Lot { HouseId = 55, Name = "Test", Size = 47, TileX = 33, TileY = 44, RoadEdge = LotEdge.MaxX, Kind = LotKind.Community });

        string path = Path.Combine(Path.GetTempPath(), $"nc-{Guid.NewGuid():N}.nhood");
        try
        {
            NeighbourhoodSerializer.Save(nb, path);
            var back = NeighbourhoodSerializer.Load(path);
            Assert.Equal(nb.Terrain.Raw.ToArray(), back.Terrain.Raw.ToArray());
            Assert.Equal(nb.Materials.Raw.ToArray(), back.Materials.Raw.ToArray());
            Assert.Equal(nb.Roads.Cells().ToList(), back.Roads.Cells().ToList());
            Assert.Equal(nb.Decorations.Items, back.Decorations.Items);
            var lot = Assert.Single(back.Lots);
            Assert.Equal((55, "Test", 47, 33, 44, LotEdge.MaxX, LotKind.Community),
                (lot.HouseId, lot.Name, lot.Size, lot.TileX, lot.TileY, lot.RoadEdge, lot.Kind));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void UndoRestoresPreviousState()
    {
        var nb = Neighbourhood.CreateFlat();
        var history = new History(nb);
        float before = nb.Terrain[100, 100];
        history.Checkpoint("raise");
        TerrainSculpt.Apply(nb.Terrain, SculptMode.Raise, new Brush(20, 1), 200, 200, 1);
        Assert.NotEqual(before, nb.Terrain[100, 100]);
        history.Undo();
        Assert.Equal(before, nb.Terrain[100, 100]);
        history.Redo();
        Assert.NotEqual(before, nb.Terrain[100, 100]);
    }
}
