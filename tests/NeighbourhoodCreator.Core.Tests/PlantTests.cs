using NeighbourhoodCreator.Core.Editing;
using NeighbourhoodCreator.Core.Lots;
using NeighbourhoodCreator.Core.Generation;
using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Core.Tests;

public class PlantTests
{
    private const uint SpellboundDead = 0xF9E11D1C;

    [Fact]
    public void EveryCatalogPlantFitsOnLots()
    {
        Assert.All(PlantCatalog.Default.Plants, p => Assert.True(p.FitsOnLots, p.Name));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void MultiTileFootprintMapsToTheGameTilesOfThePlacement(int quarter)
    {
        var nb = DemoNeighbourhood.Build();
        var lot = nb.Lots.OrderByDescending(l => l.Size).First();
        nb.Decorations.RemoveWhere(_ => true);
        var b = lot.Buildable;
        var d = DecorationScatter.FitOnLot(nb, lot, DecorationKind.Deciduous, SpellboundDead, b.X + b.Width / 2f, b.Y + b.Height / 2f, quarter);
        Assert.NotNull(d);
        nb.Decorations.Add(d.Value);
        Assert.Equal(quarter, PlantFootprint.Quarter(d.Value.Rotation));
        var (mx, mz) = PlantFootprint.MasterTile(SpellboundDead, quarter, d.Value.X, d.Value.Z);
        var (px, py) = GameLotMapping.WorldToTile(lot, mx + 0.5f, mz + 0.5f);
        // the game tiles the object covers are exactly the world tiles the editor reserved
        var game = PlaceableObjectCatalog.Find(SpellboundDead)!.Tiles(quarter * 2).Select(t => (px + t.X, py + t.Y)).Order().ToList();
        var world = PlantFootprint.Tiles(d.Value).Select(t => GameLotMapping.WorldToTile(lot, t.X + 0.5f, t.Z + 0.5f)).Order().ToList();
        Assert.Equal(game, world);
        // and nothing else can take one of those tiles
        var (tx, tz) = PlantFootprint.Tiles(d.Value).First();
        Assert.Null(DecorationScatter.FitOnLot(nb, lot, DecorationKind.Bush, PlantCatalog.LowRoundShrub, tx + 0.5f, tz + 0.5f, 0));
    }
}
