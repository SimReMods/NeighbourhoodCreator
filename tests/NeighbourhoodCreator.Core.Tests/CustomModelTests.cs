using System.IO.Compression;
using System.Numerics;
using NeighbourhoodCreator.Core.Editing;
using NeighbourhoodCreator.Core.Model;
using NeighbourhoodCreator.Core.Persistence;

namespace NeighbourhoodCreator.Core.Tests;

public class CustomModelTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"nc-model-{Guid.NewGuid():N}");

    public CustomModelTests() => Directory.CreateDirectory(Path.Combine(_dir, "tex"));

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    /// <summary>A 4 x 2 x 3 box (Y up) away from the origin, with an MTL naming one texture that exists and one that does not.</summary>
    private string WriteBox()
    {
        File.WriteAllText(Path.Combine(_dir, "box.obj"), """
            mtllib box.mtl
            v 10 0 5
            v 14 0 5
            v 14 3 5
            v 10 3 5
            v 10 0 7
            v 14 0 7
            vt 0 0
            vt 1 1
            usemtl painted
            f 1/1 2/2 3/1 4/2
            usemtl plain
            f 1 2 6 5
            """);
        File.WriteAllText(Path.Combine(_dir, "box.mtl"), """
            newmtl painted
            map_Kd -s 1 1 1 tex/paint.png
            newmtl plain
            map_Kd C:\Models\lost.jpg
            """);
        File.WriteAllBytes(Path.Combine(_dir, "tex", "paint.png"), [0x89, 0x50, 0x4E, 0x47, 1, 2, 3]);
        return Path.Combine(_dir, "box.obj");
    }

    [Fact]
    public void ReadsTheObjWithItsMaterialsAndTextures()
    {
        var files = ObjFileSet.Read(WriteBox());
        Assert.Equal("box", files.Name);
        Assert.Equal(["box.mtl", "box.obj", "tex/paint.png"], files.Files.Keys.Order());
        Assert.Equal(["C:/Models/lost.jpg"], files.Missing);
        Assert.Equal(new Vector3(4, 3, 2), files.Size(1, ModelUpAxis.Y));
        Assert.Equal(new Vector3(4, 2, 3), files.Size(1, ModelUpAxis.Z));
    }

    [Fact]
    public void ModelStandsCentredOnTheGroundAtItsScale()
    {
        var model = ObjFileSet.Read(WriteBox()).ToModel("custom/box", "Box", 0.5f, ModelUpAxis.Y);
        Assert.Equal(new Vector3(2, 1.5f, 1), model.Size);
        Assert.Equal((2, 1), (model.Type.FootprintX, model.Type.FootprintZ));
        Assert.Equal(CustomModel.Group, model.Type.Group);
        Assert.Same(model, model.Type.Custom);
        Assert.Equal(new Vector3(-1, 0, -0.5f), model.ToEditor(new Vector3(10, 0, 5)));
        Assert.Equal(new Vector3(1, 1.5f, 0.5f), model.ToEditor(new Vector3(14, 3, 7)));
        Assert.NotNull(model.File("tex\\paint.png"));
        Assert.NotNull(model.File("D:/elsewhere/paint.png"));   // by file name
        Assert.Null(model.File("lost.jpg"));
    }

    [Fact]
    public void ObjWithoutFacesIsRefused()
    {
        string path = Path.Combine(_dir, "points.obj");
        File.WriteAllText(path, "v 0 0 0\nv 1 0 0\nv 0 1 0\n");
        Assert.Throws<InvalidDataException>(() => ObjFileSet.Read(path));
        File.WriteAllText(path, "v 0 zero 0\nf 1 1 1\n");
        Assert.Throws<InvalidDataException>(() => ObjFileSet.Read(path));
    }

    [Fact]
    public void IdsAreSanitisedAndUnique()
    {
        var nb = Neighbourhood.CreateFlat();
        var files = ObjFileSet.Read(WriteBox());
        Assert.Equal("custom/my_house_v2", nb.CustomModels.UniqueId("My House (v2)"));
        nb.CustomModels.Add(files.ToModel(nb.CustomModels.UniqueId("Box"), "Box", 1, ModelUpAxis.Y));
        Assert.Equal("custom/box_2", nb.CustomModels.UniqueId("box"));
        Assert.Equal("custom/model", nb.CustomModels.UniqueId("???"));
    }

    [Fact]
    public void ModelsAndTheirPlacementsSurviveSaveAndLoad()
    {
        var nb = Neighbourhood.CreateFlat();
        var model = ObjFileSet.Read(WriteBox()).ToModel("custom/box", "Box", 2, ModelUpAxis.Z);
        nb.CustomModels.Add(model);
        Assert.Same(model.Type, nb.PropType("custom/box"));
        Assert.True(MapPropPlacer.Place(nb, "custom/box", 100, 120, 0.5f));
        Assert.True(MapPropPlacer.IndexAt(nb, 100, 120) >= 0);

        string path = Path.Combine(_dir, "map.nhood");
        NeighbourhoodSerializer.Save(nb, path);
        using (var zip = ZipFile.OpenRead(path))
            Assert.NotNull(zip.GetEntry("models/box/tex/paint.png"));

        var back = NeighbourhoodSerializer.Load(path);
        var loaded = Assert.Single(back.CustomModels.Items);
        Assert.Equal(("custom/box", "Box", "box.obj", 2f, ModelUpAxis.Z), (loaded.Id, loaded.Name, loaded.ObjFile, loaded.TilesPerUnit, loaded.Up));
        Assert.Equal(model.Files.Keys.Order(), loaded.Files.Keys.Order());
        foreach (var (name, bytes) in model.Files) Assert.Equal(bytes, loaded.Files[name]);
        Assert.Equal(model.Size, loaded.Size);
        Assert.Equal(nb.Decorations.Items, back.Decorations.Items);
        Assert.Equal(loaded.Type, back.PropType("custom/box"));
    }

    [Fact]
    public void ImportAndRemovalAreUndone()
    {
        var nb = Neighbourhood.CreateFlat();
        var history = new History(nb);
        var model = ObjFileSet.Read(WriteBox()).ToModel("custom/box", "Box", 1, ModelUpAxis.Y);
        history.Checkpoint("Import model");
        nb.CustomModels.Add(model);
        MapPropPlacer.Place(nb, model.Id, 50, 50, 0);

        history.Checkpoint("Remove model");
        nb.Decorations.RemoveWhere(d => d.Prop == model.Id);
        nb.CustomModels.Remove(model.Id);
        history.Undo();
        Assert.Same(model, Assert.Single(nb.CustomModels.Items));
        Assert.Single(nb.Decorations.Items, d => d.Prop == model.Id);
        history.Undo();
        Assert.Empty(nb.CustomModels.Items);
        Assert.Null(nb.PropType(model.Id));
    }
}
