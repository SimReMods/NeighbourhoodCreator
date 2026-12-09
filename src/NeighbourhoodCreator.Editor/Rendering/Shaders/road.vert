#version 410 core
layout(location = 0) in vec3 aPos;
layout(location = 1) in vec2 aUv;
layout(location = 2) in float aMask;
layout(location = 3) in float aShade;
layout(location = 4) in float aSnow;   // snow pass: how much of the snow look shows here

uniform mat4 uViewProj;

out vec2 vUv;
out vec3 vWorld;
flat out int vMask;
out float vShade;
out float vSnow;

void main()
{
    vUv = aUv;
    vWorld = aPos;
    vMask = int(aMask + 0.5);
    vShade = aShade;
    vSnow = aSnow;
    gl_Position = uViewProj * vec4(aPos, 1.0);
}
