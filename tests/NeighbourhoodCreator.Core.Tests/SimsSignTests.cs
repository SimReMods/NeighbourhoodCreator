using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Core.Tests;

public class SimsSignTests
{
    [Theory]
    [InlineData(NeighbourhoodRegion.Main, true)]
    [InlineData(NeighbourhoodRegion.OldTown, true)]
    [InlineData(NeighbourhoodRegion.Downtown, false)]
    [InlineData(NeighbourhoodRegion.MagicTown, false)]
    public void ShownOnTheHomeMapsOnly(NeighbourhoodRegion region, bool shown) =>
        Assert.Equal(shown, SimsSign.ShownOn(region));

    [Fact]
    public void FootStandsOnTheGroundUnderThePicture()
    {
        var nb = Neighbourhood.CreateFlat();
        var raw = nb.Terrain.Raw;
        int n = (int)Math.Sqrt(raw.Length);
        for (int i = 0; i < raw.Length; i++) raw[i] = 3 + 0.05f * (i % n) + 0.03f * (i / n);
        var o = SimsSign.Origin(nb);
        Assert.Equal(nb.Terrain.Sample(o.X, o.Z), o.Y, 2);
        var px = nb.Projection.WorldToMap(o);
        var want = SimsSign.PictureTopLeft + SimsSign.OriginInPicture;
        Assert.Equal(want.X, px.X, 2);
        Assert.Equal(want.Y, px.Y, 2);
    }
}
