using System.Runtime.InteropServices;
using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Core.Lots;

/// <summary>
/// The map with every lot as the game will show it: the lot's ground shape fitted to the game's limits
/// (<see cref="LotTerrain"/>) and its editable area in the one swatch the lot gets (<see cref="LotGroundResolver"/>),
/// with the lot's grass amount, and the lot's water tiles (levelled as the game needs them) in
/// <c>Water</c>. Works on copies; the neighbourhood is untouched.
/// <para>
/// Fitting a lot's ground is the costly part, so each lot's result is kept with a checksum of what it depends on
/// (its place and shape, the heights and paint over it, the water level): while painting, only the lots under the
/// brush are fitted again.
/// </para>
/// </summary>
public sealed class GamePreview
{
    private sealed record LotResult(int Key, LotTerrain.FittedGround Ground, int Swatch, HashSet<(int X, int Y)> Water);

    private readonly Dictionary<Guid, LotResult> _lots = new();

    public (Heightfield Terrain, SplatMap Materials, byte[] Water) Build(Neighbourhood nb)
    {
        var src = nb.Terrain;
        var terrain = new Heightfield(src.Cells, src.Spacing);
        src.Raw.CopyTo(terrain.Raw);
        var m = nb.Materials;
        var materials = new SplatMap(m.Resolution, m.Spacing);
        m.Raw.CopyTo(materials.Raw);
        var water = new byte[m.Resolution * m.Resolution];   // 255 where a lot's water tile is

        var seen = new HashSet<Guid>();
        foreach (var lot in nb.Lots)
        {
            seen.Add(lot.Id);
            int key = Checksum(nb, lot);
            if (!_lots.TryGetValue(lot.Id, out var r) || r.Key != key)
            {
                var wet = GameLotMapping.WaterTiles(nb, lot).ToHashSet();
                _lots[lot.Id] = r = new LotResult(key, LotTerrain.Fit(nb, lot, wet), LotGroundResolver.Resolve(nb, lot).Swatch, wet);
            }
            LotTerrain.Apply(terrain, lot, r.Ground);
            PaintSwatch(lot, r, materials, water);
        }
        foreach (var gone in _lots.Keys.Where(id => !seen.Contains(id)).ToList()) _lots.Remove(gone);
        terrain.MarkChanged();
        materials.MarkChanged();
        return (terrain, materials, water);
    }

    /// <summary>The lot's editable area in its one swatch: per texel the painted grass share as the swatch's grass
    /// end, the rest its bare end; water tiles marked.</summary>
    private static void PaintSwatch(Lot lot, LotResult r, SplatMap materials, byte[] water)
    {
        int res = materials.Resolution;
        float sp = materials.Spacing;
        int grassEnd = (int)TerrainMaterials.For(r.Swatch, true), bareEnd = (int)TerrainMaterials.For(r.Swatch, false);
        var e = lot.Editable;
        int i0 = Math.Max(0, (int)MathF.Ceiling(e.X / sp)), i1 = Math.Min(res - 1, (int)((e.Right - 1) / sp));
        int j0 = Math.Max(0, (int)MathF.Ceiling(e.Y / sp)), j1 = Math.Min(res - 1, (int)((e.Bottom - 1) / sp));
        var raw = materials.Raw;
        for (int j = j0; j <= j1; j++)
        for (int i = i0; i <= i1; i++)
        {
            // Grass share: grass ends over everything painted (bare ends, map-only = bare).
            int b = (j * res + i) * SplatMap.Layers;
            int total = 0, grass = 0;
            for (int k = 0; k < SplatMap.Layers; k++)
            {
                total += raw[b + k];
                if (k < TerrainMaterials.SwatchEnds && k % 2 == 0) grass += raw[b + k];
            }
            int g = total > 0 ? grass * 255 / total : 0;
            if (r.Water.Count > 0 && r.Water.Contains(GameLotMapping.WorldToTile(lot, i * sp, j * sp)))
                water[j * res + i] = 255;
            raw.Slice(b, SplatMap.Layers).Clear();
            raw[b + grassEnd] = (byte)g;
            raw[b + bareEnd] = (byte)(255 - g);
        }
    }

    /// <summary>What a lot's fitted ground and swatch depend on: its place, size and road sides, the water level, and
    /// the heights and paint over its footprint (one sample beyond, for the bilinear edges).</summary>
    private static int Checksum(Neighbourhood nb, Lot lot)
    {
        var h = new HashCode();
        h.Add(lot.TileX);
        h.Add(lot.TileY);
        h.Add(lot.Size);
        h.Add(lot.HouseId);
        h.Add(lot.RoadEdge);
        foreach (var e in lot.ExtraRoadEdges) h.Add(e);
        h.Add(lot.SideMargin);
        h.Add(lot.BackMargin);
        foreach (int mg in lot.Margins ?? []) h.Add(mg);
        h.Add(lot.NoRoadStrip);
        h.Add(nb.Settings.WaterLevel);
        var fp = lot.Footprint;
        var hf = nb.Terrain;
        int vi0 = Math.Max(0, (int)(fp.X / hf.Spacing) - 1), vi1 = Math.Min(hf.Cells, (int)(fp.Right / hf.Spacing) + 1);
        int vj0 = Math.Max(0, (int)(fp.Y / hf.Spacing) - 1), vj1 = Math.Min(hf.Cells, (int)(fp.Bottom / hf.Spacing) + 1);
        var heights = hf.Raw;
        for (int j = vj0; j <= vj1; j++)
            h.AddBytes(MemoryMarshal.AsBytes(heights.Slice(hf.Index(vi0, j), vi1 - vi0 + 1)));
        var m = nb.Materials;
        var raw = m.Raw;
        int mi0 = Math.Max(0, (int)(fp.X / m.Spacing) - 1), mi1 = Math.Min(m.Resolution - 1, (int)(fp.Right / m.Spacing) + 1);
        int mj0 = Math.Max(0, (int)(fp.Y / m.Spacing) - 1), mj1 = Math.Min(m.Resolution - 1, (int)(fp.Bottom / m.Spacing) + 1);
        for (int j = mj0; j <= mj1; j++)
            h.AddBytes(raw.Slice((j * m.Resolution + mi0) * SplatMap.Layers, (mi1 - mi0 + 1) * SplatMap.Layers));
        return h.ToHashCode();
    }
}
