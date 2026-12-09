using System.Numerics;

namespace NeighbourhoodCreator.Core.Geometry;

public readonly record struct Ray(Vector3 Origin, Vector3 Direction)
{
    public Vector3 At(float t) => Origin + Direction * t;

    /// <summary>Builds a world ray from a normalized device coordinate using an inverse view-projection.</summary>
    public static Ray FromNdc(Vector2 ndc, Matrix4x4 inverseViewProjection)
    {
        var near = Vector4.Transform(new Vector4(ndc, -1, 1), inverseViewProjection);
        var far = Vector4.Transform(new Vector4(ndc, 1, 1), inverseViewProjection);
        var a = new Vector3(near.X, near.Y, near.Z) / near.W;
        var b = new Vector3(far.X, far.Y, far.Z) / far.W;
        return new Ray(a, Vector3.Normalize(b - a));
    }
}
