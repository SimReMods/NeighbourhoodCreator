#version 410 core
// Prop picking: the same placement as decoration.vert, passing the instance's id (in the tint slot) on.
layout(location = 0) in vec3 aPos;
layout(location = 3) in vec4 aInst;   // x, y, z, scale
layout(location = 4) in vec4 aInst2;  // rotation (turn), rotation X, rotation Z, id (prop index + 1)

uniform mat4 uViewProj;

flat out uint vId;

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

void main()
{
    vId = uint(aInst2.w + 0.5);
    gl_Position = uViewProj * vec4(orientation(aInst2.xyz) * (aPos * aInst.w) + aInst.xyz, 1.0);
}
