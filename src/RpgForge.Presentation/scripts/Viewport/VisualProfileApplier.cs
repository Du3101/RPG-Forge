using Godot;
using RpgForge.Domain.Projects;
using RpgForge.Presentation.Characters;

namespace RpgForge.Presentation.Viewport;

public sealed class VisualProfileApplier
{
    private readonly SubViewportContainer _viewportContainer;
    private readonly ShaderMaterial _postMaterial;
    private readonly Shader _psxSurfaceShader;
    private readonly ModularCharacterView _characterView;
    private readonly IReadOnlyList<MeshInstance3D> _stageMeshes;

    public VisualProfileApplier(
        SubViewportContainer viewportContainer,
        ColorRect postOverlay,
        Shader psxSurfaceShader,
        ModularCharacterView characterView,
        IReadOnlyList<MeshInstance3D> stageMeshes)
    {
        _viewportContainer = viewportContainer;
        _postMaterial = (ShaderMaterial)postOverlay.Material;
        _psxSurfaceShader = psxSurfaceShader;
        _characterView = characterView;
        _stageMeshes = stageMeshes;

        BindStageMaterialsToPsxShader();
        _characterView.ApplyPsxShader(_psxSurfaceShader);
    }

    public void Apply(VisualProfile profile)
    {
        var (shrink, snapStrength, ditherStrength, colorLevels) = profile switch
        {
            VisualProfile.Clean => (1, 0.0f, 0.0f, 0.0f),
            VisualProfile.PsxSoft => (2, 0.0035f, 0.25f, 48.0f),
            VisualProfile.PsxClassic => (3, 0.0085f, 0.45f, 32.0f),
            _ => (1, 0.0f, 0.0f, 0.0f)
        };

        _viewportContainer.StretchShrink = shrink;
        _viewportContainer.TextureFilter = CanvasItem.TextureFilterEnum.Nearest;

        RenderingServer.GlobalShaderParameterSet("psx_vertex_snap_strength", snapStrength);

        _postMaterial.SetShaderParameter("dither_strength", ditherStrength);
        _postMaterial.SetShaderParameter("color_levels", colorLevels);
        _postMaterial.SetShaderParameter("pixel_scale", (float)shrink);
    }

    private void BindStageMaterialsToPsxShader()
    {
        foreach (var meshInst in _stageMeshes)
        {
            if (meshInst.Mesh is null)
            {
                continue;
            }

            var current = meshInst.GetActiveMaterial(0);
            var mat = new ShaderMaterial { Shader = _psxSurfaceShader };

            if (current is StandardMaterial3D std)
            {
                if (std.AlbedoTexture is not null)
                {
                    mat.SetShaderParameter("albedo_texture", std.AlbedoTexture);
                }

                mat.SetShaderParameter("albedo_color", std.AlbedoColor);
            }
            else
            {
                mat.SetShaderParameter("albedo_color", new Color(0.24f, 0.25f, 0.30f));
            }

            meshInst.SetSurfaceOverrideMaterial(0, mat);
        }
    }
}
