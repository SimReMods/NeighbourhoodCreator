#version 410 core
in vec2 vUv;
in vec3 vWorld;
flat in int vMask;
in float vShade;
in float vSnow;

uniform sampler2D uMacro;
uniform float uSidewalk;  // fraction of the cell width
uniform float uCurb;
uniform float uNarrow;    // >0: drop sidewalks, show only asphalt of this edge inset
uniform float uClassic;   // 1: a centre-line road look (RoadLook) instead of the 11-tile strip
uniform float uCellSize;  // tiles
uniform float uPxScale;   // grain is sized in map pixels
// RoadLook, widths in tiles
uniform float uHalfWidth;
uniform vec3 uAsphalt;
uniform float uGrain;
uniform float uKerb;
uniform vec3 uKerbOuter;
uniform vec3 uKerbInner;
uniform float uEdgeInset;
uniform float uEdgeWidth;
uniform vec3 uEdgeLine;
uniform float uCentreWidth;
uniform vec3 uCentre;
uniform float uCentreDash;
uniform float uCentreGap;
uniform float uSoftness;
uniform float uRail;
uniform float uKerbsThrough;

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


// mask bits: 1 -X, 2 +X, 4 -Y, 8 +Y neighbours; 16/32/64/128 diagonals (-X-Y, +X-Y, -X+Y, +X+Y)
bool has(int bit) { return (vMask & bit) != 0; }

// Distance from p to the segment from the cell centre to the middle of one cell edge.
float arm(vec2 p, vec2 edgeMid)
{
    vec2 a = vec2(0.5), d = edgeMid - a;
    float t = clamp(dot(p - a, d) / dot(d, d), 0.0, 1.0);
    return length(p - a - d * t);
}

// Classic look: distance to the road's centre line inside this cell. A bend (two perpendicular links) follows a
// quarter circle so corners come out round as in the game; a dead end is the arm with a round cap at the centre.
float centreDistance(vec2 p, out bool junction)
{
    bool mx = has(1), px = has(2), my = has(4), py = has(8);
    int n = int(mx) + int(px) + int(my) + int(py);
    junction = n >= 3;
    if (n == 2 && (mx || px) && (my || py))
    {
        vec2 corner = vec2(mx ? 0.0 : 1.0, my ? 0.0 : 1.0);
        return abs(length(p - corner) - 0.5);
    }
    float d = n == 0 ? length(p - vec2(0.5)) : 1e3;
    if (mx) d = min(d, arm(p, vec2(0.0, 0.5)));
    if (px) d = min(d, arm(p, vec2(1.0, 0.5)));
    if (my) d = min(d, arm(p, vec2(0.5, 0.0)));
    if (py) d = min(d, arm(p, vec2(0.5, 1.0)));
    return d;
}

// Colour of the road's cross-section at distance e (tiles) inside its edge: kerb, painted edge line, asphalt.
vec3 profile(float e, vec3 asphalt, out bool marked)
{
    marked = false;
    if (uKerb > 0.0 && e < uKerb) { marked = true; return mix(uKerbOuter, uKerbInner, e / uKerb); }
    if (uEdgeInset > 0.0 && abs(e - uEdgeInset) < uEdgeWidth * 0.5) { marked = true; return uEdgeLine; }
    return asphalt;
}

vec4 centreLineRoad()
{
    bool junction;
    float d = centreDistance(vUv, junction) * uCellSize;   // tiles from the centre line
    float aa = max(fwidth(d) * 0.75, uSoftness);
    float coverage = 1.0 - smoothstep(uHalfWidth - aa, uHalfWidth + aa, d);
    if (coverage <= 0.01) discard;
    float grain = texture(uMacro, vWorld.xz * uPxScale / 9.0).g;
    vec3 asphalt = uAsphalt * mix(1.0 - uGrain, 1.0 + uGrain, grain);
    bool marked;
    vec3 c = profile(uHalfWidth - d, asphalt, marked);
    if (junction)
    {
        // Inside the junction square both roads carry through: each one's kerbs/edge lines over the other's asphalt.
        vec2 q = (vUv - 0.5) * uCellSize;
        if (abs(q.x) < uHalfWidth && abs(q.y) < uHalfWidth)
        {
            c = asphalt;
            if (uKerbsThrough > 0.5)
            {
                bool mx = false, my = false;
                vec3 cx = asphalt, cy = asphalt;
                if (has(1) || has(2)) cx = profile(uHalfWidth - abs(q.y), asphalt, mx);
                if (has(4) || has(8)) cy = profile(uHalfWidth - abs(q.x), asphalt, my);
                if (mx) c = cx;
                if (my) c = cy;
            }
        }
    }
    else if (uCentreWidth > 0.0)
    {
        float dash = uCentreDash > 0.0 ? mod(vWorld.x + vWorld.z, uCentreDash) : 0.0;
        bool on = uCentreDash <= 0.0 || dash < uCentreDash * 0.5;
        float off = uCentreGap > 0.0 ? abs(d - uCentreGap) : d;
        if (on && off < uCentreWidth * 0.5) c = mix(c, uCentre, 0.9);
    }
    // Guard rail: dark posts and a rail along the outer edge (Vacation Island).
    if (uRail > 0.5 && !junction && uHalfWidth - d < 0.35)
    {
        float post = mod(vWorld.x + vWorld.z, 1.6);
        c = post < 0.35 ? vec3(0.25, 0.24, 0.24) : mix(c, vec3(0.42, 0.42, 0.44), 0.6);
    }
    return vec4(c * vShade, coverage);
}

void main()
{
    if (uClassic > 0.5 && vMask >= 0)
    {
        oColor = centreLineRoad();
        oColor.rgb *= 0.62 + 0.38 * sunVisibility(vWorld);   // roads are unlit art: shade them directly
        oColor.a *= vSnow;   // 1 for the plain road; the snow pass fades in
        return;
    }
    float u = vUv.x, v = vUv.y;
    float side = 10.0;
    if (vMask >= 0)
    {
        if (!has(1)) side = min(side, u);
        if (!has(2)) side = min(side, 1.0 - u);
        if (!has(4)) side = min(side, v);
        if (!has(8)) side = min(side, 1.0 - v);
        if (has(1) && has(4) && !has(16)) side = min(side, max(u, v));
        if (has(2) && has(4) && !has(32)) side = min(side, max(1.0 - u, v));
        if (has(1) && has(8) && !has(64)) side = min(side, max(u, 1.0 - v));
        if (has(2) && has(8) && !has(128)) side = min(side, max(1.0 - u, 1.0 - v));
    }
    else side = 0.0; // bridge sides: concrete

    if (uNarrow > 0.0 && vMask >= 0 && side < uNarrow) discard;
    float grain = texture(uMacro, vWorld.xz * uPxScale / 9.0).g;
    vec3 asphalt = vec3(0.34, 0.35, 0.36) * mix(0.9, 1.1, grain);
    vec3 curb = vec3(0.48, 0.48, 0.47);
    vec3 walk = vec3(0.68, 0.67, 0.64) * mix(0.95, 1.05, grain);
    vec3 c = side < uSidewalk ? walk : (side < uSidewalk + uCurb ? curb : asphalt);
    if (uNarrow > 0.0 && vMask >= 0) c = side < uNarrow + 0.025 ? curb : asphalt;
    oColor = vec4(c * vShade * (0.62 + 0.38 * sunVisibility(vWorld)), 1.0);
}
