using System.Numerics;

namespace NeighbourhoodCreator.Core.Geometry;

/// <summary>
/// The fixed isometric projection of the in-game neighbourhood map (800x600 px).
/// World space: X = tile x, Z = tile y, Y = height (in tile units). One world unit is one lot tile.
/// The projection is 2:1 dimetric (camera yawed 45°, elevated 30°), so a tile diamond
/// is <c>2 * TileHalfWidthPx</c> wide and <c>TileHalfWidthPx</c> tall on the map.
/// On screen +X goes up-right and +Z goes down-right (see <see cref="WorldToMap"/>).
/// </summary>
public sealed class MapProjection
{
    public const int MapWidth = 800;
    public const int MapHeight = 600;

    /// <summary>Half the on-map width of one tile diamond (2 at the home maps' thumbnail scale: tiles are 4x2 px).</summary>
    public double TileHalfWidthPx { get; }

    /// <summary>World ground point (x, z) that appears at the map centre (400, 300).</summary>
    public Vector2 Center { get; }

    private static readonly float Cos30 = MathF.Cos(MathF.PI / 6);
    private static readonly float Sin30 = 0.5f;
    private static readonly float InvSqrt2 = 1f / MathF.Sqrt(2f);

    /// <summary>Direction the map camera looks along (unit vector, world space).</summary>
    public static Vector3 ViewDirection { get; } = Vector3.Normalize(new Vector3(Cos30 * InvSqrt2, -Sin30, -Cos30 * InvSqrt2));

    /// <summary>Screen-right direction on the ground plane.</summary>
    public static Vector3 ScreenRight { get; } = Vector3.Normalize(new Vector3(1, 0, 1));

    public MapProjection(Vector2 center, double tileHalfWidthPx = 2.0)
    {
        Center = center;
        TileHalfWidthPx = tileHalfWidthPx;
    }

    private float A => (float)TileHalfWidthPx;

    /// <summary>On-map pixels per unit of height.</summary>
    public float HeightPx => A * MathF.Sqrt(2f) * Cos30;

    /// <summary>World point → map pixel (origin top-left of the 800x600 map).</summary>
    public Vector2 WorldToMap(Vector3 p)
    {
        float dx = p.X - Center.X, dz = p.Z - Center.Y;
        float sx = MapWidth / 2f + A * (dx + dz);
        float sy = MapHeight / 2f - A / 2f * (dx - dz) - HeightPx * p.Y;
        return new Vector2(sx, sy);
    }

    /// <summary>Map pixel → ground point (x, z) at the given height.</summary>
    public Vector2 MapToGround(Vector2 px, float height = 0)
    {
        float u = (px.X - MapWidth / 2f) / A;                       // dx + dz
        float v = (MapHeight / 2f - px.Y - HeightPx * height) / (A / 2f); // dx - dz
        return new Vector2(Center.X + (u + v) / 2f, Center.Y + (u - v) / 2f);
    }

    /// <summary>
    /// World → NDC matrix (System.Numerics row-vector convention, upload untransposed to GL)
    /// reproducing <see cref="WorldToMap"/> exactly over an 800x600 viewport.
    /// </summary>
    public Matrix4x4 ViewProjection(float depthMin, float depthMax)
    {
        var f = ViewDirection;
        float d = depthMax - depthMin;
        float kx = A / (MapWidth / 2f);
        float ky = 1f / (MapHeight / 2f);
        return new Matrix4x4(
            kx, ky * A / 2f, 2 * f.X / d, 0,
            0, ky * HeightPx, 2 * f.Y / d, 0,
            kx, -ky * A / 2f, 2 * f.Z / d, 0,
            -kx * (Center.X + Center.Y), -ky * A / 2f * (Center.X - Center.Y), -2 * depthMin / d - 1, 1);
    }

    /// <summary>Depth range (along <see cref="ViewDirection"/>) that encloses a box of world space.</summary>
    public static (float Min, float Max) DepthRange(Vector3 min, Vector3 max)
    {
        float lo = float.MaxValue, hi = float.MinValue;
        for (int i = 0; i < 8; i++)
        {
            var c = new Vector3((i & 1) == 0 ? min.X : max.X, (i & 2) == 0 ? min.Y : max.Y, (i & 4) == 0 ? min.Z : max.Z);
            float dd = Vector3.Dot(c, ViewDirection);
            lo = MathF.Min(lo, dd);
            hi = MathF.Max(hi, dd);
        }
        return (lo - 1, hi + 1);
    }

    /// <summary>Screen bounding box (map px) of a ground rectangle at the given height, plus extra headroom above.</summary>
    public RectF ScreenBounds(RectI tiles, float height, float headroomPx = 0)
    {
        var corners = new[]
        {
            WorldToMap(new Vector3(tiles.X, height, tiles.Y)),
            WorldToMap(new Vector3(tiles.Right, height, tiles.Y)),
            WorldToMap(new Vector3(tiles.X, height, tiles.Bottom)),
            WorldToMap(new Vector3(tiles.Right, height, tiles.Bottom)),
        };
        float x0 = corners.Min(c => c.X), x1 = corners.Max(c => c.X);
        float y0 = corners.Min(c => c.Y) - headroomPx, y1 = corners.Max(c => c.Y);
        return new RectF(x0, y0, x1 - x0, y1 - y0);
    }
}
