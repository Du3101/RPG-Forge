using Godot;
using RpgForge.Domain.Projects;

namespace RpgForge.Presentation.Viewport;

public static class PsxVisualHelper
{
    public static void ApplyProfile(
        SubViewportContainer viewportContainer,
        ColorRect postOverlay,
        VisualProfile profile)
    {
        var (shrink, snapStrength, ditherStrength, colorLevels) = profile switch
        {
            VisualProfile.Clean => (1, 0.0f, 0.0f, 0.0f),
            VisualProfile.PsxSoft => (2, 0.0035f, 0.25f, 48.0f),
            VisualProfile.PsxClassic => (3, 0.0085f, 0.45f, 32.0f),
            _ => (1, 0.0f, 0.0f, 0.0f)
        };

        viewportContainer.StretchShrink = shrink;
        viewportContainer.TextureFilter = CanvasItem.TextureFilterEnum.Nearest;

        RenderingServer.GlobalShaderParameterSet("psx_vertex_snap_strength", snapStrength);

        if (postOverlay.Material is ShaderMaterial postMaterial)
        {
            postMaterial.SetShaderParameter("dither_strength", ditherStrength);
            postMaterial.SetShaderParameter("color_levels", colorLevels);
            postMaterial.SetShaderParameter("pixel_scale", (float)shrink);
        }
    }

    public static ShaderMaterial ConvertToPsxMaterial(Material? source, Shader psxSurfaceShader, Color fallbackColor)
    {
        var mat = new ShaderMaterial { Shader = psxSurfaceShader };

        if (source is StandardMaterial3D std)
        {
            if (std.AlbedoTexture is not null)
            {
                mat.SetShaderParameter("albedo_texture", std.AlbedoTexture);
            }

            // Preserve tint color with alpha = 1.0 so vertex-free static models render faithfully.
            mat.SetShaderParameter("albedo_color", new Color(std.AlbedoColor.R, std.AlbedoColor.G, std.AlbedoColor.B, 1.0f));
            mat.SetShaderParameter("roughness_value", std.Roughness);
        }
        else if (source is ShaderMaterial existing)
        {
            var tex = existing.GetShaderParameter("albedo_texture");
            if (tex.VariantType != Variant.Type.Nil)
            {
                mat.SetShaderParameter("albedo_texture", tex);
            }

            var col = existing.GetShaderParameter("albedo_color");
            mat.SetShaderParameter("albedo_color", col.VariantType != Variant.Type.Nil ? col : fallbackColor);
        }
        else
        {
            mat.SetShaderParameter("albedo_color", fallbackColor);
        }

        return mat;
    }

    public static void ApplyPsxShaderRecursive(Node root, Shader psxSurfaceShader, Color fallbackColor)
    {
        if (root is MeshInstance3D meshInst && meshInst.Mesh is not null)
        {
            var surfaceCount = meshInst.Mesh.GetSurfaceCount();
            for (var s = 0; s < surfaceCount; s++)
            {
                var current = meshInst.GetActiveMaterial(s);
                meshInst.SetSurfaceOverrideMaterial(s, ConvertToPsxMaterial(current, psxSurfaceShader, fallbackColor));
            }
        }

        foreach (var child in root.GetChildren())
        {
            ApplyPsxShaderRecursive(child, psxSurfaceShader, fallbackColor);
        }
    }
}
