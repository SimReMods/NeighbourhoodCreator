#version 410 core
in vec3 vWorld;

uniform sampler2D uNoise;
uniform sampler2D uHeight;
uniform sampler2D uFlow;    // WaterFlow: (x, z) downstream direction * speed, 0.5-centred
uniform float uTime;
uniform float uPxScale;   // ripples are sized in map pixels
uniform vec2 uHeightUv; // (1 / spacing, vertex count)
uniform float uWaterLevel;
uniform vec3 uDeep;
uniform vec3 uShallow;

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


float hash(vec2 c) { return fract(sin(dot(c, vec2(127.1, 311.7))) * 43758.5453); }

uniform float uMapPixelDetail;   // 1: glints in map pixels (bakes); 0: kept a few screen pixels big (the view)

// Ripples as on the game's map: sparse, thin light dashes a few pixels long lying along the screen's horizontal,
// scattered at random over the dark blue (picked per pixel cell, so nothing repeats), each one twinkling on and off at
// its own pace. p: map-pixel-scaled world position. In the view the cells are made finer by a power of two per zoom
// step, so zoomed in the dashes stay small instead of growing into blocks, and the pattern holds still.
float ripples(vec2 p, float t)
{
    vec2 m = vec2(p.x + p.y, 0.5 * (p.y - p.x)) * 2.0;   // map pixels: x across the screen, y down it
    if (uMapPixelDetail < 0.5)
    {
        float screenPerMap = 1.0 / max(max(fwidth(m.x), fwidth(m.y)), 1e-4);
        m *= exp2(max(0.0, floor(log2(screenPerMap))));
    }
    vec2 cell = floor(vec2(m.x / 6.0, m.y));
    float own = hash(cell);
    float epoch = floor(t * 0.4 + own * 7.0);           // each dash changes on its own beat
    float on = step(0.9, hash(cell + epoch * vec2(17.0, 31.0)));
    float len = 0.35 + 0.5 * hash(cell * 1.7 + epoch);   // 2-5 pixels of the 6-pixel cell
    vec2 f = vec2(fract(m.x / 6.0), fract(m.y));
    float aa = max(fwidth(m.x) / 6.0, 0.02);
    float body = smoothstep(0.0, aa, f.x) * (1.0 - smoothstep(len - aa, len, f.x));   // soft ends
    return on * body;
}

// Gentle moving swell, visible up close: soft bands of slightly lighter and darker water drifting across.
float swell(vec2 p, float t)
{
    float a = sin(dot(p, vec2(0.11, 0.07)) + t * 0.6) * sin(dot(p, vec2(-0.05, 0.13)) - t * 0.45);
    float b = sin(dot(p, vec2(0.23, -0.17)) + t * 0.9);
    return a * 0.6 + b * 0.4;
}

void main()
{
    vec2 p = vWorld.xz * uPxScale;
    // Flow map: the pattern is carried downstream along the local flow, in two phases half a cycle apart that
    // crossfade, so it never stretches out (each phase restarts while the other one is fully visible).
    vec2 flow = (texture(uFlow, (vWorld.xz * uHeightUv.x + 0.5) / uHeightUv.y).rg * 2.0 - 1.0) * 2.2 * uPxScale;
    const float period = 3.0;   // seconds per phase
    float ph0 = fract(uTime / period), ph1 = fract(uTime / period + 0.5);
    float blend = abs(ph0 * 2.0 - 1.0);   // 0 when phase 0 is mid-cycle, 1 when it restarts
    float ripple = mix(ripples(p - flow * ph0 * period, uTime), ripples(p - flow * ph1 * period + 13.7, uTime), blend);
    float n1 = mix(texture(uNoise, (p - flow * ph0 * period * 0.5) / 160.0).r,
                   texture(uNoise, (p - flow * ph1 * period * 0.5) / 160.0 + 0.37).r, blend);

    vec3 c = mix(uDeep, uShallow, smoothstep(0.3, 0.9, n1) * 0.35);
    c *= 1.0 + 0.06 * swell(p, uTime) * (1.0 - uMapPixelDetail);   // the swell only in the view
    c = mix(c, vec3(0.62, 0.70, 0.86), ripple * 0.3);   // the game's water: calm, with thin light glints

    float ground = texture(uHeight, (vWorld.xz * uHeightUv.x + 0.5) / uHeightUv.y).r;
    float depth = uWaterLevel - ground;
    if (depth <= 0.0) discard;
    // Shallows: the game's water lightens over a band along the banks, palest at the edge.
    float shore = 1.0 - smoothstep(0.0, 2.2, depth);
    c = mix(c, vec3(0.52, 0.60, 0.74), shore * shore * 0.75);
    float alpha = mix(0.55, 0.96, smoothstep(0.0, 0.8, depth));
    oColor = vec4(c * (0.7 + 0.3 * sunVisibility(vWorld)), alpha);
}
