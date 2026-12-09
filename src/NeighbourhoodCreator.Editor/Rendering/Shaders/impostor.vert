#version 410 core
layout(location = 0) in vec2 aCorner;  // 0..1 across the picture
layout(location = 3) in vec4 aInst;    // x, y, z, scale
layout(location = 4) in vec4 aInst2;   // rotation, tilt x, tilt z (always 0 for plants), tint

uniform mat4 uViewProj;
uniform mat4 uInvViewProj;
uniform vec2 uSize;          // picture size in tiles
uniform vec2 uAnchor;        // ground point in the picture, tiles from bottom-left
uniform float uLodPixels;    // drawn only while the plant is shorter than this on screen
uniform float uModelHeight;
uniform vec2 uViewport;

out vec2 vUv;
out float vTint;

float screenHeight(vec3 base, float height)
{
    vec4 a = uViewProj * vec4(base, 1.0);
    vec4 b = uViewProj * vec4(base + vec3(0.0, height, 0.0), 1.0);
    return length((b.xy / b.w - a.xy / a.w) * 0.5 * uViewport);
}

void main()
{
    vec3 base = aInst.xyz;
    if (screenHeight(base, uModelHeight * aInst.w) >= uLodPixels)
    {
        gl_Position = vec4(2.0, 2.0, 2.0, 1.0);
        vUv = vec2(0.0);
        vTint = 0.0;
        return;
    }
    // Viewing ray through the plant (works for the orthographic map view and the perspective free camera).
    vec4 c = uViewProj * vec4(base, 1.0);
    vec2 ndc = c.xy / c.w;
    vec4 n = uInvViewProj * vec4(ndc, -1.0, 1.0);
    vec4 f = uInvViewProj * vec4(ndc, 1.0, 1.0);
    vec3 dir = normalize(f.xyz / f.w - n.xyz / n.w);
    vec3 right = normalize(vec3(-dir.z, 0.0, dir.x));   // cross(dir, up), level with the ground
    vec3 up = normalize(cross(right, dir));
    // Mirror half of the plants for variety (the picture shows a single side).
    bool flip = fract(aInst2.x * 0.1591549) > 0.5;
    vec2 corner = vec2(flip ? 1.0 - aCorner.x : aCorner.x, aCorner.y);
    vec2 offset = (aCorner * uSize - vec2(flip ? uSize.x - uAnchor.x : uAnchor.x, uAnchor.y)) * aInst.w;
    vUv = corner;
    vTint = aInst2.w;
    gl_Position = uViewProj * vec4(base + right * offset.x + up * offset.y, 1.0);
}
