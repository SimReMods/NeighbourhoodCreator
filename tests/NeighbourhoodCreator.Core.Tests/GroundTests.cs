using NeighbourhoodCreator.Core.Editing;
using NeighbourhoodCreator.Core.Lots;
using NeighbourhoodCreator.Core.Model;
using NeighbourhoodCreator.Core.Persistence;

namespace NeighbourhoodCreator.Core.Tests;

public class GroundTests
{
    [Fact]
    public void SwatchColoursFollowTheGameTable()
    {
        var sand = GroundSwatches.Get(GroundSwatches.Sand);
        // Bare end at flat-day shade 13 (stored 8 lighter: (13-8)/128 towards dark), quantised 5-6-5.
        var (r, g, b) = sand.Flat(0);
        Assert.InRange(r, 0xD0, 0xE0);
        Assert.InRange(g, 0xC8, 0xD8);
        Assert.InRange(b, 0xA0, 0xB0);
        Assert.Equal(GroundSwatches.Sand, GroundSwatches.GameDefault(28));
        Assert.Equal(GroundSwatches.Dirt, GroundSwatches.GameDefault(52));
    }

    [Fact]
    public void SwatchTexturesMapToSwatchAndEnd()
    {
        Assert.Equal(GroundSwatches.Snow, TerrainMaterials.Swatch(TerrainMaterial.SnowGrass));
        Assert.True(TerrainMaterials.IsGrassEnd(TerrainMaterial.SnowGrass));
        Assert.False(TerrainMaterials.IsGrassEnd(TerrainMaterial.SandBare));
        Assert.Equal(TerrainMaterial.MarshBare, TerrainMaterials.For(14, false));
        Assert.False(TerrainMaterials.IsSwatchEnd(TerrainMaterial.Rock));
        Assert.Equal(TerrainMaterial.DirtBare, TerrainMaterials.Parse("DryGrass"));
    }

    [Fact]
    public void LotGroundCountsBothEndsOfASwatchAsOne()
    {
        var nb = Neighbourhood.CreateFlat();
        var lot = RegionInfo.NewLot(NeighbourhoodRegion.OldTown, 52, 41, LotKind.Residential);
        lot.TileX = lot.TileY = 280;
        nb.Lots.Add(lot);
        var e = lot.Editable;
        float cx = e.X + e.Width / 2f, cz = e.Y + e.Height / 2f;
        // Sand split between its ends (40% grass, 30% bare) beats snow (30%): the swatch is sand.
        var m = nb.Materials;
        for (int j = 0; j < m.Resolution; j++)
        for (int i = 0; i < m.Resolution; i++)
        {
            m.Blend(i, j, TerrainMaterial.SnowGrass, 1);
            m.Blend(i, j, TerrainMaterial.SandBare, 0.3f / 0.7f + 0.0001f);
        }
        for (int j = 0; j < m.Resolution; j++)
        for (int i = 0; i < m.Resolution; i++)
            m.Blend(i, j, TerrainMaterial.SandGrass, 0.4f);
        var r = LotGroundResolver.Resolve(nb, lot);
        Assert.Equal(GroundSwatches.Sand, r.Swatch);
        Assert.Equal(GroundSwatches.Sand, r.Global52);                                  // house 52's own default is dirt
    }

    [Fact]
    public void GrassBrushKeepsTheSwatchAndSaves()
    {
        var nb = Neighbourhood.CreateFlat();
        MaterialPainter.Paint(nb.Materials, TerrainMaterial.LeavesGrass, new Brush(30, 1, 1), 300, 300, 10);
        MaterialPainter.PaintGrass(nb.Materials, false, new Brush(30, 1, 1), 300, 300, 10);
        int c = (int)(300 / nb.Materials.Spacing);
        Assert.True(nb.Materials.Get(c, c, TerrainMaterial.LeavesBare) > 240);
        Assert.Equal(0, nb.Materials.Get(c, c, TerrainMaterial.LeavesGrass));

        string path = Path.Combine(Path.GetTempPath(), $"ground-{Guid.NewGuid():N}.nhood");
        try
        {
            NeighbourhoodSerializer.Save(nb, path);
            var back = NeighbourhoodSerializer.Load(path);
            Assert.Equal(nb.Materials.Raw.ToArray(), back.Materials.Raw.ToArray());
        }
        finally { File.Delete(path); }
    }
}
