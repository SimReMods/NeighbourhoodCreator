using System.Numerics;
using System.Text.Json.Serialization;

namespace NeighbourhoodCreator.Core.Model;

public enum DecorationKind : byte
{
    Conifer = 0,
    Deciduous = 1,
    Bush = 2,
    Rock = 3,
    Boulder = 4,
    Flowers = 5,
    Palm = 6,
    /// <summary>A map prop (see <see cref="MapPropCatalog"/>): its model is named by <see cref="Decoration.Prop"/>.</summary>
    Prop = 7,
}

/// <summary>Which season's art a plant is drawn with on the map (the Seasonal Plants looks).</summary>
public enum PlantLook : byte { Summer = 0, Winter = 1, Autumn = 2 }

/// <summary>
/// A placed decoration. Its height is derived from the terrain at render time. <paramref name="Plant"/> is the GUID
/// of the real game object it stands for (see <see cref="PlantCatalog"/>); 0 = map art only (rocks), which cannot be
/// placed inside lots. <paramref name="Look"/> picks the season's model for the map (snowy pines on Vacation
/// Island, autumn trees in Magic Town); the game object is the same plant. <paramref name="Prop"/> is the
/// <see cref="MapPropCatalog"/> id of a map prop (Kind <see cref="DecorationKind.Prop"/>): a building or vehicle
/// that only exists in the background picture, never as a game object. It is left out of the saved JSON when null,
/// so older files load unchanged and the thousands of trees in a map don't each carry an empty field.
/// A prop's rotation is three Euler angles (radians): <paramref name="RotationX"/>, <paramref name="Rotation"/> (Y, the
/// turn about the vertical, as for plants) and <paramref name="RotationZ"/>; see <see cref="Orientation"/>. Like
/// <paramref name="Lift"/>, X and Z are left out of the JSON when 0, and plants never have them.
/// </summary>
public readonly record struct Decoration(DecorationKind Kind, float X, float Z, float Scale, float Rotation, byte Variant, uint Plant = 0,
    PlantLook Look = PlantLook.Summer,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Prop = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] float Lift = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] float RotationX = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] float RotationZ = 0)
{
    /// <summary>Map props are background art only: never part of a lot, kept when roads are drawn.</summary>
    [JsonIgnore] public bool IsProp => Kind == DecorationKind.Prop;

    /// <summary>
    /// Its Euler angles as one rotation (System.Numerics row vectors, unscaled, about its base point), applied about the
    /// map's axes in the order Z, X, Y: <see cref="RotationZ"/>, then <see cref="RotationX"/>, then the turn
    /// <see cref="Rotation"/> about the vertical (the renderer's x' = c x - s z, z' = s x + c z, i.e. a System.Numerics
    /// Y rotation by -Rotation). The turn comes last so it stays a full 360°; X, in the middle, covers ±90°. The
    /// shaders (decoration.vert, pick.vert) build the same rotation; <see cref="FromOrientation"/> is the inverse.
    /// </summary>
    [JsonIgnore] public Matrix4x4 Orientation =>
        Matrix4x4.CreateRotationZ(RotationZ) * Matrix4x4.CreateRotationX(RotationX) * Matrix4x4.CreateRotationY(-Rotation);

    /// <summary>The Euler angles (X, the turn, Z) of a rotation built as <see cref="Orientation"/> builds it.</summary>
    public static (float X, float Turn, float Z) FromOrientation(Matrix4x4 m)
    {
        // Rz * Rx * Ry: M32 = -sin x, M31 = cos x sin y, M33 = cos x cos y, M12 = sin z cos x, M22 = cos z cos x.
        float x = MathF.Asin(Math.Clamp(-m.M32, -1f, 1f));
        float y, z;
        if (MathF.Abs(m.M32) < 0.9999f)
        {
            y = MathF.Atan2(m.M31, m.M33);
            z = MathF.Atan2(m.M12, m.M22);
        }
        else
        {
            // Straight up or down: Z and Y turn about the same axis; put it all in Y.
            y = MathF.Atan2(-m.M13, m.M11);
            z = 0;
        }
        return (x, -y, z);
    }
}

/// <summary>Flat list of decorations with spatial helpers.</summary>
public sealed class DecorationLayer
{
    private readonly List<Decoration> _items = [];
    public IReadOnlyList<Decoration> Items => _items;
    public int Version { get; private set; }

    public void Add(Decoration d)
    {
        _items.Add(d);
        Version++;
    }

    public void Replace(int index, Decoration d)
    {
        _items[index] = d;
        Version++;
    }

    public void AddRange(IEnumerable<Decoration> ds)
    {
        _items.AddRange(ds);
        Version++;
    }

    public int RemoveWhere(Func<Decoration, bool> predicate)
    {
        int n = _items.RemoveAll(d => predicate(d));
        if (n > 0) Version++;
        return n;
    }

    public int RemoveInCircle(float x, float z, float radius, DecorationKind? kind = null) =>
        RemoveWhere(d => (kind is null || d.Kind == kind) && (d.X - x) * (d.X - x) + (d.Z - z) * (d.Z - z) <= radius * radius);

    public int CountInCircle(float x, float z, float radius) =>
        _items.Count(d => (d.X - x) * (d.X - x) + (d.Z - z) * (d.Z - z) <= radius * radius);

    public Decoration[] Snapshot() => [.. _items];

    public void Restore(IEnumerable<Decoration> items)
    {
        _items.Clear();
        _items.AddRange(items);
        Version++;
    }
}
