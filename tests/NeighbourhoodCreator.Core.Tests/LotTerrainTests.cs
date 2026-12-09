using NeighbourhoodCreator.Core.Lots;
using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Core.Tests;

public class LotTerrainTests
{
    /// <summary>A flat neighbourhood with one lot (road on its MinY side) and a hill on its back half.</summary>
    private static (Neighbourhood Nb, Lot Lot) HillLot(float hillTiles)
    {
        var nb = Neighbourhood.CreateFlat();
        var lot = new Lot { HouseId = 65, TileX = 110, TileY = 121, Size = 41, RoadEdge = LotEdge.MinY };
        nb.Lots.Add(lot);
        var hf = nb.Terrain;
        float cx = lot.TileX + lot.Size / 2f, cz = lot.TileY + lot.Size * 0.7f;
        for (int j = 0; j <= hf.Cells; j++)
        for (int i = 0; i <= hf.Cells; i++)
        {
            float x = i * hf.Spacing, z = j * hf.Spacing;
            float d = MathF.Sqrt((x - cx) * (x - cx) + (z - cz) * (z - cz));
            hf[i, j] += hillTiles * MathF.Max(0, 1 - d / 14);
        }
        hf.MarkChanged();
        return (nb, lot);
    }

    [Fact]
    public void HeightsAreRelativeToTheRoad_AndFitTheGameLimits()
    {
        var (nb, lot) = HillLot(3);
        var heights = LotTerrain.Heights(nb, lot);
        Assert.InRange(heights.Corners[3, 3], -0.05f, 0.05f);                 // a corner on the flat part
        float peak = heights.Corners.Cast<float>().Max();
        Assert.InRange(peak, 2.5f, 3.05f);

        var alt = LotAltitude.Fit(heights, GameLotMapping.RoadEdges(lot), []);
        Assert.InRange((int)alt.Cast<byte>().Max(), LotAltitude.Terrace, LotAltitude.MaxRange);   // ~3 tiles ≈ 14 steps → 12
        var (highest, _) = LotTerrain.Summary(nb, lot);
        Assert.InRange(highest, 2.0f, 3.1f);
    }

    [Fact]
    public void MatchGame_ThenLevel()
    {
        var (nb, lot) = HillLot(3);
        // Dig below the road too: the game cannot show that.
        var hf = nb.Terrain;
        for (int i = (lot.TileX + 25) / 2; i <= (lot.TileX + 35) / 2; i++)
        for (int j = (lot.TileY + 15) / 2; j <= (lot.TileY + 20) / 2; j++)
            hf[i, j] -= 2;
        hf.MarkChanged();
        Assert.True(LotTerrain.Summary(nb, lot).Adjusted > 1);

        LotTerrain.FitToGame(nb, lot);
        Assert.True(LotTerrain.Summary(nb, lot).Adjusted < 0.8f);

        LotTerrain.Level(nb, lot);
        Assert.True(LotTerrain.Summary(nb, lot).Highest < 0.05f);
    }
}
