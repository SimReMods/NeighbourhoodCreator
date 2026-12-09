using Hexa.NET.ImGui;

namespace NeighbourhoodCreator.Editor.UI.ImGuiBackend;

/// <summary>ImGui handles for app-owned GL textures (ImGui texture ids are GL texture names, see <see cref="ImGuiRenderer"/>).</summary>
public static class ImGuiTextures
{
    public static unsafe ImTextureRef Of(uint glTexture) => new(null, glTexture);
}
