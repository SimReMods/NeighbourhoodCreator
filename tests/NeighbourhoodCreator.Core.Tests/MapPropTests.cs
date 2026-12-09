using System.IO.Compression;
using System.Numerics;
using NeighbourhoodCreator.Core.Editing;
using NeighbourhoodCreator.Core.Lots;
using NeighbourhoodCreator.Core.Generation;
using NeighbourhoodCreator.Core.Model;
using NeighbourhoodCreator.Core.Persistence;

namespace NeighbourhoodCreator.Core.Tests;

public class MapPropTests
{
    [Fact]
    public void CatalogHasPropsForEveryRegionWithAPicture()
    {
        var catalog = MapPropCatalog.Default;
        Assert.True(catalog.Props.Count >= 12);
        Assert.Equal(catalog.Props.Count, catalog.Props.Select(p => p.Id).Distinct().Count());
        foreach (var region in new[] { NeighbourhoodRegion.Downtown, NeighbourhoodRegion.StudioTown, NeighbourhoodRegion.VacationIsland,
                     NeighbourhoodRegion.MagicTown, NeighbourhoodRegion.OldTown })
            Assert.NotEmpty(catalog.In(region));
        Assert.NotNull(catalog.Find("water_tower"));
        Assert.All(catalog.Props, p => Assert.True(p.FootprintX > 0 && p.FootprintZ > 0 && p.DefaultScale > 0, p.Id));
    }

    [Fact]
    public void PropsSurviveSaveAndLoad()
    {
        var nb = Neighbourhood.CreateFlat();
        nb.Decorations.Add(new Decoration(DecorationKind.Conifer, 50, 60, 1.2f, 0.5f, 2));
        Assert.True(MapPropPlacer.Place(nb, "water_tower", 120, 140, 1.25f));
        Assert.True(MapPropPlacer.Place(nb, "studio_hangar", 200, 210, 0, 1.5f));
        Assert.False(MapPropPlacer.Place(nb, "no_such_prop", 10, 10, 0));

        string path = Path.Combine(Path.GetTempPath(), $"nc-{Guid.NewGuid():N}.nhood");
        try
        {
            NeighbourhoodSerializer.Save(nb, path);
            var back = NeighbourhoodSerializer.Load(path);
            Assert.Equal(nb.Decorations.Items, back.Decorations.Items);
            var tower = Assert.Single(back.Decorations.Items, d => d.Prop == "water_tower");
            Assert.Equal((DecorationKind.Prop, 120f, 140f, 1.25f, 0u), (tower.Kind, tower.X, tower.Z, tower.Rotation, tower.Plant));

            // Plain decorations keep the old JSON shape: no "Prop" field, so earlier files and builds still agree.
            using var zip = ZipFile.OpenRead(path);
            using var reader = new StreamReader(zip.GetEntry("neighbourhood.json")!.Open());
            string json = reader.ReadToEnd();
            Assert.Equal(2, json.Split("\"Prop\":").Length - 1);
            Assert.DoesNotContain("IsProp", json);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void TiltsSurviveSaveAndLoadAndAreOmittedWhenZero()
    {
        var nb = Neighbourhood.CreateFlat();
        Assert.True(MapPropPlacer.Place(nb, "water_tower", 120, 140, 0.5f));
        Assert.True(MapPropPlacer.Place(nb, "police_car", 150, 160, 0));
        nb.Decorations.Replace(0, nb.Decorations.Items[0] with { RotationX = 0.25f, RotationZ = -0.4f, Lift = 1.5f });

        string path = Path.Combine(Path.GetTempPath(), $"nc-{Guid.NewGuid():N}.nhood");
        try
        {
            NeighbourhoodSerializer.Save(nb, path);
            var back = NeighbourhoodSerializer.Load(path);
            Assert.Equal(nb.Decorations.Items, back.Decorations.Items);
            var tower = back.Decorations.Items[0];
            Assert.Equal((0.25f, -0.4f, 1.5f), (tower.RotationX, tower.RotationZ, tower.Lift));

            // Only the tilted prop carries the fields; the derived rotation is never saved.
            using var zip = ZipFile.OpenRead(path);
            using var reader = new StreamReader(zip.GetEntry("neighbourhood.json")!.Open());
            string json = reader.ReadToEnd();
            Assert.Equal(1, json.Split("\"RotationX\":").Length - 1);
            Assert.Equal(1, json.Split("\"RotationZ\":").Length - 1);
            Assert.DoesNotContain("Orientation", json);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void OrientationIsEulerZxyAndReadsBack()
    {
        static void Near(Vector3 expected, Vector3 actual) => Assert.True(Vector3.Distance(expected, actual) < 1e-5f, $"{expected} != {actual}");
        var d = new Decoration(DecorationKind.Prop, 0, 0, 1, MathF.PI / 2, 0, Prop: "water_tower");
        // The turn alone is the renderer's: x' = c x - s z, z' = s x + c z.
        Near(new Vector3(0, 0, 1), Vector3.Transform(Vector3.UnitX, d.Orientation));
        // Without a turn, X and Z lean the top about the map's own axes.
        var upright = d with { Rotation = 0 };
        Near(new Vector3(0, MathF.Cos(0.3f), MathF.Sin(0.3f)), Vector3.Transform(Vector3.UnitY, (upright with { RotationX = 0.3f }).Orientation));
        Near(new Vector3(-MathF.Sin(0.3f), MathF.Cos(0.3f), 0), Vector3.Transform(Vector3.UnitY, (upright with { RotationZ = 0.3f }).Orientation));
        // The three angles come back out of the matrix.
        var any = d with { RotationX = 0.4f, Rotation = 2.1f, RotationZ = -0.7f };
        var (x, turn, z) = Decoration.FromOrientation(any.Orientation);
        Assert.Equal(0.4f, x, 4);
        Assert.Equal(2.1f, turn, 4);
        Assert.Equal(-0.7f, z, 4);
    }

    [Fact]
    public void PropsIgnoreRoadsAndAreKeptWhenRoadsAreDrawn()
    {
        var nb = Neighbourhood.CreateFlat();
        var cells = RoadEditor.LineCells((3, 3), (10, 3));
        RoadEditor.Apply(nb, cells, add: true);
        var r = nb.Roads.CellRect(5, 3);
        float x = r.X + r.Width / 2f, z = r.Y + r.Height / 2f;
        Assert.True(MapPropPlacer.Place(nb, "arch_bridge", x, z, 0));
        Assert.True(MapPropPlacer.Place(nb, "fire_truck", x + 20, z, 0));
        RoadEditor.Apply(nb, RoadEditor.LineCells((3, 3), (12, 3)), add: true);
        Assert.Equal(2, nb.Decorations.Items.Count(d => d.IsProp));
    }

    [Fact]
    public void RemoveAtFindsTheTurnedFootprint()
    {
        var nb = Neighbourhood.CreateFlat();
        // The ferry is 10 x 37 tiles; turned a quarter it lies along X.
        Assert.True(MapPropPlacer.Place(nb, "ferry", 200, 200, MathF.PI / 2));
        Assert.Equal(-1, MapPropPlacer.IndexAt(nb, 200, 215));
        Assert.True(MapPropPlacer.RemoveAt(nb, 215, 200));
        Assert.Empty(nb.Decorations.Items);
    }
}

public class ObjPropScannerTests
{
    [Fact]
    public void FindsObjPropsWithGroupAndFootprint()
    {
        string root = Path.Combine(Path.GetTempPath(), $"objprops-{Guid.NewGuid():N}");
        string dir = Path.Combine(root, "Sims2", "landmark", "neighborhoodSilo");
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllText(Path.Combine(dir, "neighborhoodSilo.obj"),
                "mtllib neighborhoodSilo.mtl\nv -3 -2 0\nv 3 2 0\nv 0 0 15\nf 1 2 3\n");
            var props = NeighbourhoodCreator.Core.Model.ObjPropScanner.Scan(root).ToList();
            var p = Assert.Single(props);
            Assert.Equal("obj/Sims2/landmark/neighborhoodSilo/neighborhoodSilo", p.Id);
            Assert.Equal("Sims 2 · landmark", p.Group);
            Assert.Equal("Silo", p.Name);
            Assert.Equal((6, 4), (p.FootprintX, p.FootprintZ));
            Assert.Null(p.Region);
        }
        finally { Directory.Delete(root, true); }
    }
}

public class PropThumbnailConflictTests
{
    [Fact]
    public void TallPropInFrontOfALotIsFoundAndAShortOneIsNot()
    {
        var nb = NeighbourhoodCreator.Core.Model.Neighbourhood.CreateFlat();
        var lot = new NeighbourhoodCreator.Core.Model.Lot { HouseId = 1, Size = 41, TileX = 280, TileY = 280 };
        nb.Lots.Add(lot);
        // In front of the lot on the map: just below its bottom corner on screen (screen y grows with z - x), outside
        // the lot; a tall prop there rises into the lot's diamond.
        var f = lot.Footprint;
        float x = f.X - 3, z = f.Bottom + 3;
        var id = NeighbourhoodCreator.Core.Model.MapPropCatalog.Default.Props[0].Id;
        NeighbourhoodCreator.Core.Editing.MapPropPlacer.Place(nb, id, x, z, 0, 1);
        var tall = NeighbourhoodCreator.Core.Editing.PropThumbnailConflicts.Find(nb, _ => (0, 60));
        var shortOne = NeighbourhoodCreator.Core.Editing.PropThumbnailConflicts.Find(nb, _ => (0, 0.5f));
        Assert.Contains(tall, c => c.Lot == lot && !c.Hidden);
        Assert.Empty(shortOne);
    }

    [Fact]
    public void PropStandingOnALotIsHidden()
    {
        var nb = NeighbourhoodCreator.Core.Model.Neighbourhood.CreateFlat();
        var lot = new NeighbourhoodCreator.Core.Model.Lot { HouseId = 1, Size = 41, TileX = 280, TileY = 280 };
        nb.Lots.Add(lot);
        var e = lot.Editable;
        var id = NeighbourhoodCreator.Core.Model.MapPropCatalog.Default.Props[0].Id;
        NeighbourhoodCreator.Core.Editing.MapPropPlacer.Place(nb, id, e.X + e.Width / 2f, e.Y + e.Height / 2f, 0, 1);
        var found = NeighbourhoodCreator.Core.Editing.PropThumbnailConflicts.Find(nb, _ => (0, 2));
        Assert.Contains(found, c => c.Lot == lot && c.Hidden);
    }
}
