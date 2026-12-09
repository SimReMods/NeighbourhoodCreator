using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Core.Editing;

/// <summary>
/// Places and removes map props. Unlike plants they follow none of the lot or road rules: a prop is part of the
/// background picture only (it never becomes a game object, and the game draws a lot's own view instead of the
/// picture), so it may stand anywhere on the map, on lots, roads and water included.
/// </summary>
public static class MapPropPlacer
{
    /// <summary>Adds prop <paramref name="id"/> centred on (x, z), turned <paramref name="rotation"/> radians; false
    /// when the id is unknown or the point is off the world.</summary>
    public static bool Place(Neighbourhood nb, string id, float x, float z, float rotation, float? scale = null)
    {
        if (nb.PropType(id) is not { } type) return false;
        if (x < 0 || z < 0 || x >= nb.WorldSize || z >= nb.WorldSize) return false;
        nb.Decorations.Add(Create(type, x, z, rotation, scale ?? type.DefaultScale));
        return true;
    }

    public static Decoration Create(MapPropType type, float x, float z, float rotation, float scale) =>
        new(DecorationKind.Prop, x, z, scale, rotation, 0, Plant: 0, Prop: type.Id);

    /// <summary>
    /// Height a prop stands at: the ground, or the water surface over water. The ferry floats and the bridges span
    /// rivers, so their models are built around the water line (hulls and piers reach below 0).
    /// </summary>
    public static float BaseHeight(Neighbourhood nb, float x, float z) => MathF.Max(nb.Terrain.Sample(x, z), nb.Settings.WaterLevel);

    /// <summary>Height the prop stands at: its ground (<see cref="BaseHeight(Neighbourhood, float, float)"/>) plus
    /// its own lift (raised or sunk with the gizmo).</summary>
    public static float BaseHeight(Neighbourhood nb, Decoration d) => BaseHeight(nb, d.X, d.Z) + d.Lift;

    /// <summary>The prop nearest to (x, z) whose footprint (grown by a tile) contains the point, or -1.</summary>
    public static int IndexAt(Neighbourhood nb, float x, float z)
    {
        int best = -1;
        float bestD = float.MaxValue;
        var items = nb.Decorations.Items;
        for (int i = 0; i < items.Count; i++)
        {
            var d = items[i];
            if (!d.IsProp || nb.PropType(d.Prop) is not { } type) continue;
            // Into the prop's own frame (the renderer turns models by +rotation about Y).
            float dx = x - d.X, dz = z - d.Z, c = MathF.Cos(d.Rotation), s = MathF.Sin(d.Rotation);
            float lx = c * dx + s * dz, lz = -s * dx + c * dz;
            float hx = type.FootprintX * d.Scale / 2 + 1, hz = type.FootprintZ * d.Scale / 2 + 1;
            if (MathF.Abs(lx) > hx || MathF.Abs(lz) > hz) continue;
            float dist = dx * dx + dz * dz;
            if (dist < bestD) (best, bestD) = (i, dist);
        }
        return best;
    }

    /// <summary>Removes the prop under (x, z), if any.</summary>
    public static bool RemoveAt(Neighbourhood nb, float x, float z)
    {
        int i = IndexAt(nb, x, z);
        if (i < 0) return false;
        var target = nb.Decorations.Items[i];
        bool removed = false;
        nb.Decorations.RemoveWhere(d => !removed && d == target && (removed = true));
        return removed;
    }
}
