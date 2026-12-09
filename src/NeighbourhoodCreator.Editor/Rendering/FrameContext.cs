using System.Numerics;
using NeighbourhoodCreator.Editor.Rendering.Gl;

namespace NeighbourhoodCreator.Editor.Rendering;

/// <summary>Per-frame values shared by all render passes. <paramref name="Shadow"/> is null when shadows are off.</summary>
public readonly record struct FrameContext(Matrix4x4 ViewProjection, SceneLighting Lighting, float Time, ShadowMap? Shadow = null)
{
    /// <summary>How dark full shadow is (the map art's shadows are soft and fairly light).</summary>
    public const float ShadowStrength = 0.8f;

    /// <summary>Hands the shadow map to a receiving shader (or switches its shadows off).</summary>
    public void ApplyShadow(ShaderProgram p)
    {
        if (Shadow is { } s) s.Apply(p, ShadowStrength);
        else p.Set("uShadowStrength", 0f);
    }
}
