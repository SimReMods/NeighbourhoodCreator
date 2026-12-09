using System.Numerics;
using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Core.Editing;

/// <summary>
/// A map prop that a lot's thumbnail will cover in the game: <paramref name="Hidden"/> when it stands on the lot
/// (the thumbnail hides it, and props are never part of a lot), else partly, where it reaches into the lot.
/// </summary>
public sealed record PropConflict(int PropIndex, Lot Lot, bool Hidden);

/// <summary>
/// In the game each lot's thumbnail (its editable area and what stands on it) is drawn over the baked background.
/// A prop standing outside a lot but tall enough to reach into that lot's diamond on the map is painted into the
/// background there, so the thumbnail covers that part of it: in the game it looks cut off at the lot's border.
/// This finds such props: their box, projected onto the map, overlaps another lot's editable diamond.
/// </summary>
public static class PropThumbnailConflicts
{
    /// <param name="heights">A prop type's lowest and highest point (tiles at scale 1).</param>
    public static List<PropConflict> Find(Neighbourhood nb, Func<MapPropType, (float Bottom, float Top)> heights)
    {
        var result = new List<PropConflict>();
        if (nb.Lots.Count == 0) return result;
        var proj = nb.Projection;
        var diamonds = nb.Lots.Select(l => (Lot: l, Shape: Diamond(nb, l))).ToList();
        var items = nb.Decorations.Items;
        for (int i = 0; i < items.Count; i++)
        {
            var d = items[i];
            if (!d.IsProp || nb.PropType(d.Prop) is not { } type) continue;
            var (bottom, top) = heights(type);
            var shape = Silhouette(nb, d, type, MathF.Max(bottom, 0) * d.Scale, top * d.Scale);
            foreach (var (lot, diamond) in diamonds)
            {
                if (!Overlap(shape, diamond)) continue;
                // Standing in the editable area: the thumbnail covers it entirely (it is not part of the lot).
                result.Add(new PropConflict(i, lot, lot.Editable.Contains(d.X, d.Z)));
            }
        }
        return result;
    }

    /// <summary>The lot's editable area on the map: the diamond its thumbnail covers (roofs aside).</summary>
    private static Vector2[] Diamond(Neighbourhood nb, Lot lot)
    {
        var e = lot.Editable;
        float ground = TerrainSculpt.AverageInRect(nb.Terrain, e);
        return [Map(nb, e.X, ground, e.Y), Map(nb, e.Right, ground, e.Y), Map(nb, e.Right, ground, e.Bottom), Map(nb, e.X, ground, e.Bottom)];
    }

    /// <summary>
    /// The prop's box (footprint shrunk a little: models rarely fill it), turned and tilted with the prop, as map
    /// points, top and bottom.
    /// </summary>
    private static Vector2[] Silhouette(Neighbourhood nb, Decoration d, MapPropType type, float bottom, float top)
    {
        float hx = type.FootprintX * d.Scale / 2 * 0.8f, hz = type.FootprintZ * d.Scale / 2 * 0.8f;
        var basePoint = new Vector3(d.X, MapPropPlacer.BaseHeight(nb, d), d.Z);
        var orientation = d.Orientation;
        var pts = new List<Vector2>(8);
        foreach (var (lx, lz) in new[] { (-hx, -hz), (hx, -hz), (hx, hz), (-hx, hz) })
        foreach (float y in new[] { bottom, top })
            pts.Add(nb.Projection.WorldToMap(basePoint + Vector3.Transform(new Vector3(lx, y, lz), orientation)));
        return Hull(pts);
    }

    private static Vector2 Map(Neighbourhood nb, float x, float y, float z) => nb.Projection.WorldToMap(new Vector3(x, y, z));

    /// <summary>Convex hull (monotone chain).</summary>
    private static Vector2[] Hull(List<Vector2> p)
    {
        p.Sort((a, b) => a.X != b.X ? a.X.CompareTo(b.X) : a.Y.CompareTo(b.Y));
        var h = new List<Vector2>();
        static float Cross(Vector2 o, Vector2 a, Vector2 b) => (a.X - o.X) * (b.Y - o.Y) - (a.Y - o.Y) * (b.X - o.X);
        foreach (var pass in new[] { p, Enumerable.Reverse(p).ToList() })
        {
            int start = h.Count;
            foreach (var q in pass)
            {
                while (h.Count >= start + 2 && Cross(h[^2], h[^1], q) <= 0) h.RemoveAt(h.Count - 1);
                h.Add(q);
            }
            h.RemoveAt(h.Count - 1);
        }
        return [.. h];
    }

    /// <summary>Separating-axis test for two convex polygons (overlap by more than a pixel).</summary>
    private static bool Overlap(Vector2[] a, Vector2[] b)
    {
        foreach (var poly in new[] { a, b })
            for (int i = 0; i < poly.Length; i++)
            {
                var edge = poly[(i + 1) % poly.Length] - poly[i];
                if (edge.LengthSquared() < 1e-8f) continue;
                var axis = Vector2.Normalize(new Vector2(-edge.Y, edge.X));
                float aMin = a.Min(v => Vector2.Dot(v, axis)), aMax = a.Max(v => Vector2.Dot(v, axis));
                float bMin = b.Min(v => Vector2.Dot(v, axis)), bMax = b.Max(v => Vector2.Dot(v, axis));
                if (aMax < bMin + 1 || bMax < aMin + 1) return false;
            }
        return true;
    }
}
