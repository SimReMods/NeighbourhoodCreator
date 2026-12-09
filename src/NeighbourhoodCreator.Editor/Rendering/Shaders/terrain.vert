#version 410 core
layout(location = 0) in vec3 aPos;
layout(location = 1) in vec3 aNormal;

uniform mat4 uViewProj;
uniform vec2 uSplatScale; // (1 / spacing, resolution)

out vec3 vWorld;
out vec3 vNormal;
out vec2 vSplatUv;

void main()
{
    vWorld = aPos;
    vNormal = aNormal;
    vSplatUv = (aPos.xz * uSplatScale.x + 0.5) / uSplatScale.y;
    gl_Position = uViewProj * vec4(aPos, 1.0);
}
