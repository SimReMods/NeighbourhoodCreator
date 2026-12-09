#version 410 core
in vec3 vWorld;
in vec3 vNormal;
in vec2 vSplatUv;

uniform sampler2DArray uMaterials;
uniform sampler2D uSplatIdx;   // per texel: its 4 strongest materials (ids / 255)
uniform sampler2D uSplatWgt;   // and their weights (sum 1)
uniform sampler2D uSwatchFlat; // swatch colours pre-blended: rgb = flat colour x weight, a = swatch weight
uniform sampler2D uSwatchDark; // rgb = blade colour x weight, a = grass-end weight
uniform sampler2D uArtFlat;    // outside lots: the swatch ends in the map's own colours, x weight
uniform sampler2D uLotMask;    // r = a lot's editable area (the game's lot look shows there)
uniform float uLotLook;        // 1: lots in the game's lot look (the game preview); 0: all painted art

uniform sampler2D uLotWater;   // game preview: r = a lot's water tile (drawn at the lot's own height)
uniform float uTime;
uniform sampler2D uMacro;

uniform vec3 uSunDir;
uniform vec3 uSunColor;
uniform vec3 uAmbient;
uniform float uWaterLevel;
uniform float uTexScale;
uniform float uPxScale;   // map pixels per tile / 4 (1 on the home maps, 2 on the expansion maps)

uniform vec4 uBrush;       // x, z, radius, visible
uniform vec4 uBrushColor;
uniform float uGridSize;
uniform float uShowGrid;
// A road grid whose lines follow the game's lots (RoadNetwork.SetLines): its line positions, else uLineCount 0.
const int MaxGridLines = 64;
uniform int uLineCount;
uniform float uLinesX[MaxGridLines];
uniform float uLinesY[MaxGridLines];

// Distance (tiles) from v to the nearest of the moved grid lines along one axis (0: x, 1: z).
float lineDistance(float v, int axis)
{
    int lo = 0, hi = uLineCount - 1;
    while (hi - lo > 1)
    {
        int mid = (lo + hi) / 2;
        if ((axis == 0 ? uLinesX[mid] : uLinesY[mid]) <= v) lo = mid; else hi = mid;
    }
    float a = axis == 0 ? uLinesX[lo] : uLinesY[lo], b = axis == 0 ? uLinesX[hi] : uLinesY[hi];
    return min(abs(v - a), abs(v - b));
}

out vec4 oColor;
// Sun shadow (Gl/ShadowMap): 1 = in full sun, lower under trees and props; 3x3 filtered for soft edges.
uniform sampler2DShadow uShadowMap;
uniform mat4 uShadowVP;
uniform float uShadowTexel;
uniform float uShadowStrength;   // 0: no shadows
float sunVisibility(vec3 world)
{
    if (uShadowStrength <= 0.0) return 1.0;
    vec4 c = uShadowVP * vec4(world, 1.0);
    vec3 p = c.xyz / c.w * 0.5 + 0.5;
    if (p.x < 0.0 || p.y < 0.0 || p.x > 1.0 || p.y > 1.0 || p.z > 1.0) return 1.0;
    float s = 0.0;
    for (int i = -1; i <= 1; i++)
    for (int j = -1; j <= 1; j++)
        s += texture(uShadowMap, vec3(p.xy + vec2(i, j) * uShadowTexel * 1.5, p.z - 0.0004));
    return mix(1.0, s / 9.0, uShadowStrength);
}


uniform vec3 uTint[35];   // per-material colour of this map (map-only materials: NeighbourhoodSettings.MaterialColours)
uniform vec3 uBase[35];   // each material's base colour: its grain varies around it
uniform float uGrain[35]; // per-material grain strength of this map (NeighbourhoodSettings.MaterialGrain)

// Swatch textures (the first 30 materials: a lot-ground swatch's grass end, then its bare end) are coloured as the
// game colours a lot's ground: the swatch's colour table at flat sunlit shade, with the game's blades.
uniform sampler2D uSwatchPalette; // 32 x 32: row = swatch (flat colour), 16 + swatch (blade colour); column = grass row
uniform sampler2D uBlades;        // the game's blade texture: R = reveal threshold, G = darkness, A = streak present
uniform float uBladeMapPixels;    // 1: a blade per map pixel (bakes); 0: per screen pixel (the editor's view)
uniform vec2 uSplatScale;         // (1 / spacing, resolution)

vec3 gTriplanar;   // triplanar weights (x, y, z) for the map-only textures

vec3 mapOnly(int id)
{
    vec3 t = texture(uMaterials, vec3(vWorld.xz * uTexScale, float(id))).rgb * gTriplanar.y;
    if (gTriplanar.x > 0.01) t += texture(uMaterials, vec3(vWorld.zy * uTexScale, float(id))).rgb * gTriplanar.x;
    if (gTriplanar.z > 0.01) t += texture(uMaterials, vec3(vWorld.xy * uTexScale, float(id))).rgb * gTriplanar.z;
    return (uBase[id] + (t - uBase[id]) * uGrain[id]) * uTint[id];
}

vec3 groundAlbedo()
{
    // Swatch textures: pre-blended per texel, filtered by the GPU.
    vec4 sf = texture(uSwatchFlat, vSplatUv);
    vec4 sd = texture(uSwatchDark, vSplatUv);
    float swatchW = sf.a, grassW = sd.a;
    vec3 flatC = sf.rgb, darkC = sd.rgb;

    // Map-only materials (rock, concrete...): only where some are painted.
    vec3 mapC = vec3(0.0);
    float mapW = 0.0;
    if (swatchW < 0.995)
    {
        int res = int(uSplatScale.y);
        vec2 st = vSplatUv * uSplatScale.y - 0.5;
        ivec2 base = ivec2(floor(st));
        vec2 f = fract(st);
        for (int k = 0; k < 4; k++)
        {
            ivec2 o = ivec2(k & 1, k >> 1);
            ivec2 at = clamp(base + o, ivec2(0), ivec2(res - 1));
            vec4 ids = texelFetch(uSplatIdx, at, 0) * 255.0 + 0.5;
            vec4 ws = texelFetch(uSplatWgt, at, 0);
            float bw = (o.x == 1 ? f.x : 1.0 - f.x) * (o.y == 1 ? f.y : 1.0 - f.y);
            for (int s = 0; s < 4; s++)
            {
                float w = ws[s] * bw;
                int id = int(ids[s]);
                if (w <= 0.0 || id < 30) continue;
                // Rock keeps its texture; the flat map-only grounds (clay, concrete, pavers...) take the map's smooth
                // colour, so they do not show a repeating tile.
                mapC += (id == 30 ? mapOnly(id) : uBase[id] * uTint[id]) * w;
                mapW += w;
            }
        }
    }

    // Blades, as the game draws them: a streak shows where its threshold is at or below the density
    // 0.35 x grass + a zoom term, 20-60 shades darker than the ground under it.
    vec3 swatchC = flatC;
    if (swatchW > 0.001)
    {
        vec2 mp = vec2(vWorld.x + vWorld.z, 0.5 * (vWorld.z - vWorld.x)) * 2.0 * uPxScale;
        // The map's painted art: its own colours, smooth (the 15-bit dither of bakes gives the art's fine grain).
        vec3 art = texture(uArtFlat, vSplatUv).rgb;
        float inLot = texture(uLotMask, vSplatUv).r * uLotLook;
        if (uBladeMapPixels < 0.5)
        {
            // Zoomed in, the game's blades stay one screen pixel, pinned to the ground: finer by a power of two per
            // zoom step, so the pattern holds still while zooming and panning.
            float screenPerMap = 1.0 / max(max(fwidth(mp.x), fwidth(mp.y)), 1e-4);
            mp *= exp2(max(0.0, floor(log2(screenPerMap))));
        }
        vec4 bl = texelFetch(uBlades, ivec2(mod(floor(mp), vec2(128.0, 64.0))), 0);
        float grass = grassW / swatchW;
        if (bl.a > 0.5 && bl.r <= 0.35 * grass + 0.1) swatchC = mix(flatC, darkC, (20.0 + 40.0 * bl.g) / 60.0);
        swatchC = mix(art, swatchC, smoothstep(0.3, 0.7, inLot));
        // The palette is lit flat ground: undo the scene's flat-ground light so lighting gives it back on level ground.
        vec3 flatLight = uAmbient + uSunColor * max(uSunDir.y, 0.0);
        swatchC /= max(flatLight, vec3(0.05));
    }
    return (swatchC + mapC) / max(swatchW + mapW, 1e-4);
}

void main()
{
    // Triplanar on steep ground: a top-down projection smears textures down cliff faces.
    vec3 nn = normalize(vNormal);
    vec3 tw = pow(abs(nn), vec3(4.0));
    gTriplanar = tw / (tw.x + tw.y + tw.z);
    vec3 c = groundAlbedo();

    float macro = texture(uMacro, vWorld.xz * uPxScale / 260.0).r * 0.6 + texture(uMacro, vWorld.xz * uPxScale / 61.0).g * 0.4;
    c *= mix(0.92, 1.07, macro); // the game map's grass is fairly even

    vec3 n = normalize(vNormal);
    float ndl = max(dot(n, uSunDir), 0.0);
    vec3 lit = c * (uAmbient + uSunColor * ndl * sunVisibility(vWorld));

    // Game preview: the lot's water layer, on its levelled tiles (the game draws it at the tile's height).
    float lotWater = texture(uLotWater, vSplatUv).r;
    if (lotWater > 0.5)
    {
        vec2 p = vWorld.xz * uPxScale;
        float ripple = texture(uMacro, p / 23.0 + vec2(uTime * 0.01, uTime * 0.006)).g * 0.5
                     + texture(uMacro, p / 9.0 - vec2(uTime * 0.008, -uTime * 0.012)).r * 0.5;
        vec3 water = mix(vec3(0.09, 0.2, 0.46), vec3(0.2, 0.36, 0.62), ripple);
        lit = mix(lit, water * (uAmbient + uSunColor * max(uSunDir.y, 0.0)), smoothstep(0.5, 0.7, lotWater));
    }

    float depth = uWaterLevel - vWorld.y;
    if (depth > 0.0)
        lit = mix(lit, vec3(0.05, 0.09, 0.22), clamp(depth / 2.5, 0.0, 0.9));

    if (uShowGrid > 0.0)
    {
        vec2 d = uLineCount > 0 ? vec2(lineDistance(vWorld.x, 0), lineDistance(vWorld.z, 1))
                                : abs(fract(vWorld.xz / uGridSize - 0.5) - 0.5) * uGridSize;
        vec2 g = d / max(fwidth(vWorld.xz), vec2(1e-4));
        float line = 1.0 - min(min(g.x, g.y), 1.0);
        lit = mix(lit, vec3(1.0), line * 0.35 * uShowGrid);
    }

    if (uBrush.w > 0.0)
    {
        float d = length(vWorld.xz - uBrush.xy);
        float px = max(fwidth(d), 1e-4) * 1.5;
        float ring = 1.0 - smoothstep(0.0, px, abs(d - uBrush.z));
        float fill = (1.0 - step(uBrush.z, d)) * 0.08;
        lit = mix(lit, uBrushColor.rgb, clamp(ring * uBrushColor.a + fill, 0.0, 1.0));
    }

    oColor = vec4(lit, 1.0);
}
