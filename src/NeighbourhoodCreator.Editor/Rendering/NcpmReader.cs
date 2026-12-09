using System.IO.Compression;
using System.Numerics;

namespace NeighbourhoodCreator.Editor.Rendering;

/// <summary>
/// An .ncpm model: its vertex-coloured triangles, and for version 3 its textured triangles and their texture (PNG).
/// Both triangle lists are in the decoration mesh layout: interleaved pos3, normal3 (flat, from the winding), then
/// colour3 or uv (u, v, 0).
/// </summary>
public sealed record NcpmModel(float[] Coloured, float[] Textured, byte[]? TexturePng);

/// <summary>
/// Reads .ncpm models: gzip, "NCPM", u16 version, u8 footprint w, u8 footprint h, [v2+: u16 units per tile],
/// u32 triangle count, then per vertex int16 x, y, z and u8 r, g, b. Version 1 (plants) is
/// fixed at 1/2048 tile, which caps a model at 16 tiles; version 2 (map props) names its own
/// precision so a 60-tile bridge fits. Version 3 (map props textured from the game's pictures) follows with u32
/// textured triangle count, per vertex int16 x, y, z and u16 u, v (0..65535 across the texture, v from its top row),
/// then u32 byte count and the texture as a PNG.
/// </summary>
public static class NcpmReader
{
    /// <summary>The vertex-coloured triangles only (plants have no others).</summary>
    public static float[] Read(Stream compressed) => ReadModel(compressed).Coloured;

    public static NcpmModel ReadModel(Stream compressed)
    {
        using var gz = new GZipStream(compressed, CompressionMode.Decompress);
        using var r = new BinaryReader(gz);
        if (new string(r.ReadChars(4)) != "NCPM") throw new InvalidDataException("Not an .ncpm model.");
        int version = r.ReadUInt16();
        if (version is not (1 or 2 or 3)) throw new InvalidDataException($"Model version {version} is not supported.");
        r.ReadByte();
        r.ReadByte(); // footprint w, h (tiles)
        float units = version == 1 ? 2048f : r.ReadUInt16();
        var coloured = Triangles(r, units, () => new Vector3(r.ReadByte(), r.ReadByte(), r.ReadByte()) / 255f);
        if (version < 3) return new NcpmModel(coloured, [], null);
        var textured = Triangles(r, units, () => new Vector3(r.ReadUInt16() / 65535f, r.ReadUInt16() / 65535f, 0));
        var png = r.ReadBytes(r.ReadInt32());
        return new NcpmModel(coloured, textured, png);
    }

    /// <summary>A u32 triangle count and that many triangles of int16 positions, each followed by its attribute.</summary>
    private static float[] Triangles(BinaryReader r, float units, Func<Vector3> attribute)
    {
        int triangles = r.ReadInt32();
        var data = new float[triangles * 3 * 9];
        Span<Vector3> p = stackalloc Vector3[3];
        Span<Vector3> a = stackalloc Vector3[3];
        for (int t = 0; t < triangles; t++)
        {
            for (int k = 0; k < 3; k++)
            {
                p[k] = new Vector3(r.ReadInt16(), r.ReadInt16(), r.ReadInt16()) / units;
                a[k] = attribute();
            }
            var n = Vector3.Cross(p[1] - p[0], p[2] - p[0]);
            n = n.LengthSquared() > 1e-12f ? Vector3.Normalize(n) : Vector3.UnitY;
            for (int k = 0; k < 3; k++)
            {
                int o = (t * 3 + k) * 9;
                data[o] = p[k].X; data[o + 1] = p[k].Y; data[o + 2] = p[k].Z;
                data[o + 3] = n.X; data[o + 4] = n.Y; data[o + 5] = n.Z;
                data[o + 6] = a[k].X; data[o + 7] = a[k].Y; data[o + 8] = a[k].Z;
            }
        }
        return data;
    }
}
