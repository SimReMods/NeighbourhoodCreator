#version 410 core
in vec2 vUv;
in float vTint;
uniform sampler2D uPicture;
uniform float uAlphaCut;   // low with multisampling (alpha to coverage smooths the edge), higher without
out vec4 oColor;
void main()
{
    vec4 t = texture(uPicture, vUv);   // premultiplied
    if (t.a < uAlphaCut) discard;
    oColor = vec4(t.rgb / t.a * vTint, t.a);
}
