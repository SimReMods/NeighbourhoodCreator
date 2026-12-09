using System.Numerics;
using NeighbourhoodCreator.Core.Editing;
using NeighbourhoodCreator.Core.Lots;
using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Core.Tests;

public class LotTests
{
    private static Neighbourhood WithStraightRoads()
    {
        var nb = Neighbourhood.CreateFlat();
        // A horizontal road (along X) and a vertical one (along Z) through the map centre.
        RoadEditor.Apply(nb, RoadEditor.LineCells((14, 27), (40, 27)), add: true);
        RoadEditor.Apply(nb, RoadEditor.LineCells((27, 14), (27, 40)), add: true);
        return nb;
    }

    [Theory]
    [InlineData(LotEdge.MinY)]
    [InlineData(LotEdge.MaxY)]
    [InlineData(LotEdge.MinX)]
    [InlineData(LotEdge.MaxX)]
    public void EditableAreaMatchesGameGeometry(LotEdge edge)
    {
        var nb = Neighbourhood.CreateFlat();
        var lot = new Lot { HouseId = 1, Size = 47, RoadEdge = edge, TileX = 250, TileY = 260 };
        var layout = new GameLotMapLayout { HeadroomPx = 0 };
        float h = nb.Settings.BaseHeight;
        var game = layout.MapRect(nb, lot, h);
        var world = nb.Projection.ScreenBounds(lot.Editable, h);
        // The game's thumbnail is the editable diamond, one pixel narrower (2(A+B) - 1).
        Assert.InRange(game.X - world.X, -1.01f, 1.01f);
        Assert.InRange(game.Y - world.Y, -1.01f, 1.01f);
        Assert.InRange(game.Width - world.Width, -1.01f, 0.01f);
        Assert.InRange(game.Height - world.Height, -0.01f, 0.01f);
        var ge = GameLotMapping.Editable(lot);
        Assert.Equal(lot.Editable.Width * lot.Editable.Height, ge.Width * ge.Depth);
    }

    [Fact]
    public void LotSnapsWithRoadStripOnTheRoad()
    {
        var nb = WithStraightRoads();
        var placer = new LotPlacer(new GameLotMapLayout());
        var cell = nb.Roads.CellRect(20, 27);
        var cursor = new Vector2(cell.X + 5, cell.Bottom + 25); // just below the horizontal road
        var p = placer.Snap(nb, cursor, new Lot { Size = 41 });
        Assert.NotNull(p);
        Assert.True(p!.IsValid, string.Join("; ", p.Issues.Select(i => i.Message)));
        Assert.Equal(LotEdge.MinY, p.Candidate.RoadEdge);
        Assert.Equal(cell.Y, p.Candidate.RoadStrip.Y);
        Assert.Equal(1f, LotPlacer.RoadCoverage(nb.Roads, p.Candidate.RoadStrip));
        Assert.False(nb.Roads.Overlaps(p.Candidate.Buildable));
    }

    [Fact]
    public void OverlappingLotIsRejected()
    {
        // Editable areas may not overlap (road strips and margins may: see LotsAcrossTheRoadMayShareTheStrip).
        var nb = WithStraightRoads();
        var placer = new LotPlacer(new GameLotMapLayout());
        var cell = nb.Roads.CellRect(20, 27);
        var cursor = new Vector2(cell.X + 5, cell.Bottom + 25);
        var first = placer.Snap(nb, cursor, new Lot { Size = 41 })!;
        LotPlacer.Commit(nb, first, new Lot { HouseId = 1, Size = 41 });
        var second = placer.Evaluate(nb, first.Candidate.Clone());
        Assert.False(second.IsValid);
    }

    [Fact]
    public void LotsAcrossTheRoadMayShareTheStrip()
    {
        var nb = WithStraightRoads();
        var placer = new LotPlacer(new GameLotMapLayout());
        var cell = nb.Roads.CellRect(20, 27);
        var below = placer.Snap(nb, new Vector2(cell.X + 5, cell.Bottom + 25), new Lot { Size = 41 })!;
        LotPlacer.Commit(nb, below, new Lot { HouseId = 1, Size = 41 });
        var above = placer.Snap(nb, new Vector2(cell.X + 5, cell.Y - 25), new Lot { Size = 41 })!;
        Assert.Equal(LotEdge.MaxY, above.Candidate.RoadEdge);
        Assert.DoesNotContain(above.Issues, i => i.Message.StartsWith("Overlaps"));
    }

    [Fact]
    public void LotNextToACrossingBecomesACornerLot()
    {
        var nb = WithStraightRoads();
        var placer = new LotPlacer(new GameLotMapLayout());
        var horizontal = nb.Roads.CellRect(28, 27);
        var vertical = nb.Roads.CellRect(27, 28);
        // just below the horizontal road and right of the vertical one
        var p = placer.Snap(nb, new Vector2(vertical.Right + 22, horizontal.Bottom + 18), new Lot { Size = 41 });
        Assert.NotNull(p);
        Assert.True(p!.IsValid, string.Join("; ", p.Issues.Select(i => i.Message)));
        Assert.Equal(new[] { LotEdge.MinX, LotEdge.MinY }, p.Candidate.RoadEdges.Order().ToArray());
        foreach (var strip in p.Candidate.RoadStrips) Assert.Equal(1f, LotPlacer.RoadCoverage(nb.Roads, strip));
        Assert.False(nb.Roads.Overlaps(p.Candidate.Buildable));
        Assert.Equal((30, 30), (p.Candidate.Buildable.Width, p.Candidate.Buildable.Height));
    }

    [Fact]
    public void LotBetweenTwoParallelRoadsGetsThreeRoads()
    {
        var nb = Neighbourhood.CreateFlat();
        RoadEditor.Apply(nb, RoadEditor.LineCells((14, 27), (40, 27)), add: true);
        RoadEditor.Apply(nb, RoadEditor.LineCells((27, 27), (27, 40)), add: true);
        RoadEditor.Apply(nb, RoadEditor.LineCells((29, 27), (29, 40)), add: true);
        var placer = new LotPlacer(new GameLotMapLayout());
        var gap = nb.Roads.CellRect(28, 28);
        var p = placer.Snap(nb, new Vector2(gap.X + gap.Width / 2f, gap.Y + 12), new Lot { Size = 33 });
        Assert.NotNull(p);
        Assert.Equal(3, p!.Candidate.RoadEdges.Count());
        Assert.True(p.IsValid, string.Join("; ", p.Issues.Select(i => i.Message)));
    }

    [Fact]
    public void CornerLotSurvivesSaveAndClone()
    {
        var lot = new Lot { Size = 41, RoadEdge = LotEdge.MinY, ExtraRoadEdges = [LotEdge.MaxX] };
        var c = lot.Clone();
        c.ExtraRoadEdges.Add(LotEdge.MinX);
        Assert.Single(lot.ExtraRoadEdges);
        Assert.Equal(11, lot.EdgeInset(LotEdge.MaxX));
        Assert.Equal(lot.SideMargin, lot.EdgeInset(LotEdge.MinX));
        Assert.Equal(lot.BackMargin, lot.EdgeInset(LotEdge.MaxY));
    }

    [Fact]
    public void HouseIdPoolSkipsUsedIds()
    {
        var lots = new[] { new Lot { HouseId = 1 }, new Lot { HouseId = 2 } };
        Assert.Equal(3, HouseIdPool.NextFree(lots));
        Assert.Equal(41, HouseIdPool.MainMap.Length);
    }
}

public class BlockLotTests
{
    [Fact]
    public void LotSpanningABlockGetsRoadStripsOnAllFourSides()
    {
        var nb = NeighbourhoodCreator.Core.Model.Neighbourhood.CreateFlat();
        // A ring road around a block three cells across: cells 20..24 on each side, the block inside is 21..23.
        for (int k = 20; k <= 24; k++)
        {
            nb.Roads.Set(k, 20, true); nb.Roads.Set(k, 24, true);
            nb.Roads.Set(20, k, true); nb.Roads.Set(24, k, true);
        }
        nb.Roads.MarkChanged();
        var placer = new NeighbourhoodCreator.Core.Editing.LotPlacer(new NeighbourhoodCreator.Core.Lots.GameLotMapLayout());
        var block = nb.Roads.CellRect(22, 22);
        var p = placer.Snap(nb, new System.Numerics.Vector2(block.X + block.Width / 2f, block.Y + block.Height / 2f),
            new NeighbourhoodCreator.Core.Model.Lot { Size = 55 });
        Assert.NotNull(p);
        Assert.True(p!.IsValid, string.Join("; ", p.Issues.Select(i => i.Message)));
        Assert.Equal(4, p.Candidate.RoadEdges.Count());
    }
}
