using System.Numerics;
using NeighbourhoodCreator.Core.Geometry;

namespace NeighbourhoodCreator.Core.Tests;

public class ProjectionTests
{
    private readonly MapProjection _p = new(new Vector2(297, 297));

    [Fact]
    public void TileStepsMatchTheGame()
    {
        // game +x = world +Z: (+2, +1) px; game +y = world -X: (-2, +1) px
        var o = _p.WorldToMap(new Vector3(100, 0, 100));
        Assert.Equal(new Vector2(2, 1), _p.WorldToMap(new Vector3(100, 0, 101)) - o);
        Assert.Equal(new Vector2(-2, 1), _p.WorldToMap(new Vector3(99, 0, 100)) - o);
    }

    [Fact]
    public void CenterMapsToMapCenter() =>
        Assert.Equal(new Vector2(400, 300), _p.WorldToMap(new Vector3(297, 0, 297)));

    [Theory]
    [InlineData(10, 20, 0)]
    [InlineData(700, 580, 5)]
    [InlineData(400, 300, -2)]
    public void MapToGroundInvertsWorldToMap(float px, float py, float h)
    {
        var g = _p.MapToGround(new Vector2(px, py), h);
        var back = _p.WorldToMap(new Vector3(g.X, h, g.Y));
        Assert.Equal(px, back.X, 3);
        Assert.Equal(py, back.Y, 3);
    }

    [Fact]
    public void ViewProjectionMatchesWorldToMap()
    {
        var m = _p.ViewProjection(-1000, 1000);
        foreach (var w in new[] { new Vector3(50, 3, 400), new Vector3(300, 10, 20), new Vector3(500, -1, 500) })
        {
            var c = Vector4.Transform(new Vector4(w, 1), m);
            var px = new Vector2((c.X / c.W + 1) * 400, (1 - c.Y / c.W) * 300);
            var expected = _p.WorldToMap(w);
            Assert.Equal(expected.X, px.X, 2);
            Assert.Equal(expected.Y, px.Y, 2);
            Assert.InRange(c.Z / c.W, -1, 1);
        }
    }
}
