#version 410 core
layout(location = 0) in vec3 aPos;
layout(location = 1) in vec3 aNormal;
layout(location = 2) in vec3 aColor;
layout(location = 3) in vec4 aInst;   // x, y, z, scale
layout(location = 4) in vec4 aInst2;  // rotation, tilt x, tilt z, tint

uniform mat4 uViewProj;
uniform float uLodPixels;    // > 0: hide instances shorter than this on screen (their picture is drawn instead)
uniform float uModelHeight;  // tiles
uniform vec2 uViewport;      // pixels

out vec3 vNormal;
out vec3 vColor;
out vec2 vUv;     // textured props carry their uv in the colour attribute
out float vTint;

// The instance's rotation from its turn, tilt x and tilt z (radians): turned about its own up axis, then tilted about
// The instance's Euler rotation (a.x = the turn, a.y = rotation X, a.z = rotation Z; radians), applied about the map's
// axes in the order Z, X, then the turn about the vertical: Decoration.Orientation on the CPU. GLSL matrices are the
// transposes of System.Numerics' (column vectors), so the product runs the other way.
mat3 orientation(vec3 a)
{
    float cy = cos(-a.x), sy = sin(-a.x), cx = cos(a.y), sx = sin(a.y), cz = cos(a.z), sz = sin(a.z);
    mat3 ry = mat3(cy, 0.0, -sy, 0.0, 1.0, 0.0, sy, 0.0, cy);
    mat3 rx = mat3(1.0, 0.0, 0.0, 0.0, cx, sx, 0.0, -sx, cx);
    mat3 rz = mat3(cz, sz, 0.0, -sz, cz, 0.0, 0.0, 0.0, 1.0);
    return ry * rx * rz;
}

float screenHeight(vec3 base, float height)
{
    vec4 a = uViewProj * vec4(base, 1.0);
    vec4 b = uViewProj * vec4(base + vec3(0.0, height, 0.0), 1.0);
    return length((b.xy / b.w - a.xy / a.w) * 0.5 * uViewport);
}

void main()
{
    if (uLodPixels > 0.0 && screenHeight(aInst.xyz, uModelHeight * aInst.w) < uLodPixels)
    {
        gl_Position = vec4(2.0, 2.0, 2.0, 1.0); // outside the clip volume
        vNormal = vec3(0.0, 1.0, 0.0);
        vColor = vec3(0.0);
        vUv = vec2(0.0);
        vTint = 1.0;
        return;
    }
    mat3 r = orientation(aInst2.xyz);
    vNormal = r * aNormal;
    vColor = aColor * aInst2.w;
    vUv = aColor.xy;
    vTint = aInst2.w;
    gl_Position = uViewProj * vec4(r * (aPos * aInst.w) + aInst.xyz, 1.0);
}
