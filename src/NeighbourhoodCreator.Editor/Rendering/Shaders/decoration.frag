#version 410 core
in vec3 vNormal;
in vec3 vColor;
in vec2 vUv;
in float vTint;
uniform sampler2D uTex;
uniform float uTextured;  // 1: the colour comes from uTex at vUv (OBJ props), cut out where it is transparent
uniform vec3 uSunDir;
uniform vec3 uSunColor;
uniform vec3 uAmbient;
uniform float uBaked;   // 1 for real plant models: their art lighting is baked into the colours
uniform float uFrost;   // winter trees: whiten upward-facing needles
uniform float uSoftLight; // 1 for map props: gentle shading, as they stand for the game's pre-lit art
out vec4 oColor;
void main()
{
    vec3 base = vColor;
    if (uTextured > 0.5)
    {
        vec4 t = texture(uTex, vUv);
        if (t.a < 0.5) discard;
        base = t.rgb * vTint;
    }
    vec3 n = normalize(vNormal);
    if (uBaked > 0.5)
    {
        // Leaves are two-sided cards: light them by the side facing the sun, softly, over the baked shading.
        float ndl = abs(dot(n, uSunDir));
        vec3 c = mix(base, vec3(0.86, 0.9, 0.95), uFrost * smoothstep(-0.2, 0.7, abs(n.y)));
        oColor = vec4(c * (0.9 + 0.3 * ndl), 1.0);   // matched to the darkness of the maps' tree crowns
        return;
    }
    if (uSoftLight > 0.5)
    {
        // Flat albedo models: the scene's sun direction, but a light falloff so faces turned away from the sun
        // stay as bright as the painted buildings in the game's pictures.
        oColor = vec4(base * (0.72 + 0.4 * max(dot(n, uSunDir), 0.0)), 1.0);
        return;
    }
    float ndl = max(dot(n, uSunDir), 0.0);
    float sky = 0.5 + 0.5 * n.y;
    oColor = vec4(base * (uAmbient * (0.7 + 0.3 * sky) + uSunColor * ndl), 1.0);
}
