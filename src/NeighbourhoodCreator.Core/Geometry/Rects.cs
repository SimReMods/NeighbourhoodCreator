namespace NeighbourhoodCreator.Core.Geometry;

/// <summary>Integer rectangle in tile space. Right/Bottom are exclusive.</summary>
public readonly record struct RectI(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;
    public int Bottom => Y + Height;
    public bool IsEmpty => Width <= 0 || Height <= 0;

    public bool Intersects(RectI o) => X < o.Right && o.X < Right && Y < o.Bottom && o.Y < Bottom;
    public bool Contains(int x, int y) => x >= X && x < Right && y >= Y && y < Bottom;
    public bool Contains(float x, float y) => x >= X && x < Right && y >= Y && y < Bottom;
    public RectI Inflate(int by) => new(X - by, Y - by, Width + 2 * by, Height + 2 * by);

    public static RectI FromCorners(int x0, int y0, int x1, int y1) =>
        new(Math.Min(x0, x1), Math.Min(y0, y1), Math.Abs(x1 - x0), Math.Abs(y1 - y0));
}

/// <summary>Float rectangle (used for map-pixel bounds).</summary>
public readonly record struct RectF(float X, float Y, float Width, float Height)
{
    public float Right => X + Width;
    public float Bottom => Y + Height;
    public bool Intersects(RectF o) => X < o.Right && o.X < Right && Y < o.Bottom && o.Y < Bottom;
    public bool Within(RectF outer) => X >= outer.X && Y >= outer.Y && Right <= outer.Right && Bottom <= outer.Bottom;
}
