using NeighbourhoodCreator.Core.Generation;
using NeighbourhoodCreator.Core.Model;
using NeighbourhoodCreator.Core.Persistence;

namespace NeighbourhoodCreator.Core.Tests;

public class RegionTests
{
    public static TheoryData<NeighbourhoodRegion> Regions()
    {
        var data = new TheoryData<NeighbourhoodRegion>();
        foreach (var r in RegionNeighbourhood.Available) data.Add(r);
        return data;
    }

    [Theory]
    [MemberData(nameof(Regions))]
    public void EveryRegionHasAFlatMapAtItsScale(NeighbourhoodRegion region)
    {
        var nb = RegionNeighbourhood.BuildFlat(region);
        Assert.Equal(region, nb.Settings.Region);
        Assert.Equal(RegionInfo.TileHalfWidthPx(region), nb.Settings.TileHalfWidthPx);
        Assert.Equal(RegionInfo.RoadCellSize(region), nb.Roads.CellSize);
        Assert.Empty(nb.Roads.Cells());
        Assert.Empty(nb.Lots);
        Assert.NotEmpty(nb.Settings.MaterialColours);
    }

    [Fact]
    public void FlatRegionMapSurvivesSaveAndLoad()
    {
        var nb = RegionNeighbourhood.BuildFlat(NeighbourhoodRegion.StudioTown);
        string path = Path.Combine(Path.GetTempPath(), $"region-{Guid.NewGuid():N}.nhood");
        try
        {
            NeighbourhoodSerializer.Save(nb, path);
            var back = NeighbourhoodSerializer.Load(path);
            Assert.Equal(nb.Settings.Region, back.Settings.Region);
            Assert.Equal(nb.Settings.ProjectionOffset, back.Settings.ProjectionOffset);
            Assert.Equal(nb.Settings.MaterialColours.Keys.Order(), back.Settings.MaterialColours.Keys.Order());
            Assert.Equal(nb.Roads.CellSize, back.Roads.CellSize);
            Assert.Equal(nb.Terrain.Cells, back.Terrain.Cells);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void HouseRangesMatchTheGame()
    {
        Assert.Equal(Enumerable.Range(21, 10), RegionInfo.Houses(NeighbourhoodRegion.Downtown));
        Assert.Equal(Enumerable.Range(40, 9), RegionInfo.Houses(NeighbourhoodRegion.VacationIsland));
        Assert.Equal(Enumerable.Range(81, 9), RegionInfo.Houses(NeighbourhoodRegion.StudioTown));
        Assert.Equal(Enumerable.Range(90, 9), RegionInfo.Houses(NeighbourhoodRegion.MagicTown));
        Assert.Equal(41, RegionInfo.Houses(NeighbourhoodRegion.OldTown).Count);
        Assert.DoesNotContain(99, RegionInfo.Houses(NeighbourhoodRegion.MagicTown));
        Assert.Equal(4.0, RegionInfo.TileHalfWidthPx(NeighbourhoodRegion.MagicTown));
        Assert.Equal(2.0, RegionInfo.TileHalfWidthPx(NeighbourhoodRegion.OldTown));
    }
}

public class OldTownLotTests(Xunit.Abstractions.ITestOutputHelper output)
{
    /// <summary>The game's Old Town lots: house → lot size and map anchor.</summary>
    private static readonly Dictionary<int, (int Size, int X, int Y)> OldTownLots = new()
    {
        [1] = (56, 480, 84), [2] = (56, 722, 75), [3] = (54, 578, 142), [4] = (50, 506, 177),
        [5] = (52, 658, 214), [6] = (43, 456, 262), [7] = (48, 589, 249), [8] = (50, 735, 265),
        [9] = (43, 538, 303), [10] = (50, 667, 299), [50] = (47, 87, 104), [51] = (41, 226, 110),
        [52] = (47, 84, 182), [53] = (47, 147, 213), [54] = (47, 163, 143), [55] = (47, 227, 172),
        [56] = (47, 303, 213), [57] = (41, 74, 253), [58] = (54, 225, 262), [59] = (41, 133, 296),
        [60] = (47, 181, 331), [61] = (47, 52, 347), [62] = (41, 208, 396), [63] = (47, 76, 412),
        [64] = (41, 14, 458), [65] = (41, 77, 490), [66] = (46, 143, 444), [67] = (41, 273, 428),
        [68] = (41, 298, 350), [69] = (41, 359, 319), [70] = (60, 421, 368), [71] = (45, 699, 413),
        [72] = (45, 765, 444), [73] = (60, 595, 453), [74] = (41, 534, 504), [75] = (45, 467, 534),
        [76] = (41, 400, 577), [77] = (47, 672, 508), [78] = (47, 592, 551), [79] = (41, 660, 580),
        [80] = (41, 730, 542),
    };

    /// <summary>
    /// The shipped Old Town map has the game's lots: each house's size, at the game's map anchor (a few pixels
    /// off where Maxis' lots facing one road disagree on where it is), its road strips on road, all valid in the editor.
    /// </summary>
    [Fact]
    public void OldTownLotsAreTheGamesOwn()
    {
        var nb = DemoNeighbourhood.Build();
        var placer = new Editing.LotPlacer(new Lots.GameLotMapLayout());
        Assert.Equal(NeighbourhoodRegion.OldTown, nb.Settings.Region);
        Assert.False(nb.Roads.IsRegular);
        Assert.Equal(OldTownLots.Keys.Order(), nb.Lots.Select(l => l.HouseId).Order());
        foreach (var lot in nb.Lots)
        {
            var game = OldTownLots[lot.HouseId];
            var (x, y) = placer.Layout.LotLocation(nb, lot);
            float off = MathF.Sqrt((x - game.X) * (x - game.X) + (y - game.Y) * (y - game.Y));
            var p = placer.Evaluate(nb, lot, lot);
            output.WriteLine($"{lot.HouseId}: anchor off {off:0.0} px; " + string.Join("; ", p.Issues.Select(i => i.Message)));
            Assert.Equal(game.Size, lot.Size);
            Assert.True(off < 8, $"lot {lot.HouseId} is {off:0.0} px off");
            Assert.True(p.IsValid, $"lot {lot.HouseId}: {string.Join("; ", p.Issues.Select(i => i.Message))}");
            Assert.All(lot.RoadStrips, s => Assert.True(Editing.LotPlacer.RoadCoverage(nb.Roads, s) >= 0.7f, $"lot {lot.HouseId} strip"));
        }
    }
}
