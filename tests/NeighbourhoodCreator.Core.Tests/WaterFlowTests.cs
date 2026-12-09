using System.Numerics;
using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Core.Tests;

public class WaterFlowTests(Xunit.Abstractions.ITestOutputHelper output)
{
    [Fact]
    public void RiverFlowsTowardsTheMapEdgeAndAClosedPondIsStill()
    {
        var nb = Neighbourhood.CreateFlat();
        var hf = nb.Terrain;
        int n = hf.VertexCount;
        // A river 8 vertices wide running along x from the middle of the map to its +x edge, and a separate pond.
        for (int j = 0; j < n; j++)
        for (int i = 0; i < n; i++)
        {
            bool river = i >= n / 2 && Math.Abs(j - n / 2) < 4;
            bool pond = Math.Abs(i - n / 4) < 5 && Math.Abs(j - n / 4) < 5;
            hf[i, j] = river || pond ? -1 : 4;
        }
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var flow = WaterFlow.Compute(hf, 0);
        output.WriteLine($"{n}x{n} vertices: {sw.ElapsedMilliseconds} ms");

        var mid = flow[(n / 2) * n + (3 * n / 4)];
        Assert.True(mid.X > 0.05f && MathF.Abs(mid.Y) < mid.X * 0.3f, $"river flow {mid}");   // downstream: +x, along the channel
        Assert.Equal(Vector2.Zero, flow[(n / 4) * n + (n / 4)]);                              // closed pond: still
        Assert.Equal(Vector2.Zero, flow[5 * n + 5]);                                          // dry ground
    }
}
