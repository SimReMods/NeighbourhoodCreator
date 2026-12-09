#version 410 core
// 15-bit colour (5 bits per channel) with 4x4 ordered dithering, like the game's 8-bit dithered map art.
in vec2 vUv;
uniform sampler2D uScene;
uniform float uPixel;   // framebuffer pixels per dither cell (map pixels, not retina pixels)
out vec4 oColor;
const float bayer[16] = float[](0.0, 8.0, 2.0, 10.0, 12.0, 4.0, 14.0, 6.0, 3.0, 11.0, 1.0, 9.0, 15.0, 7.0, 13.0, 5.0);
void main()
{
    vec3 c = texture(uScene, vUv).rgb;
    ivec2 cell = ivec2(floor(gl_FragCoord.xy / uPixel)) & 3;
    float t = (bayer[cell.y * 4 + cell.x] + 0.5) / 16.0;
    oColor = vec4(min(floor(c * 31.0 + t), 31.0) / 31.0, 1.0);
}
