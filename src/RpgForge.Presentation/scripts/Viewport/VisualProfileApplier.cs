using Godot;
using RpgForge.Domain.Projects;
using RpgForge.Presentation.Characters;

namespace RpgForge.Presentation.Viewport;

public sealed class VisualProfileApplier
{
    private readonly SubViewportContainer _viewportContainer;
    private readonly ColorRect _postOverlay;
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
        _postOverlay = postOverlay;
        _psxSurfaceShader = psxSurfaceShader;
        _characterView = characterView;
        _stageMeshes = stageMeshes;

        BindStageMaterialsToPsxShader();
        _characterView.ApplyPsxShader(_psxSurfaceShader);
    }

    public void Apply(VisualProfile profile) =>
        PsxVisualHelper.ApplyProfile(_viewportContainer, _postOverlay, profile);

    private void BindStageMaterialsToPsxShader()
    {
        var fallback = new Color(0.24f, 0.25f, 0.30f);
        foreach (var meshInst in _stageMeshes)
        {
            if (meshInst.Mesh is null)
            {
                continue;
            }

            var current = meshInst.GetActiveMaterial(0);
            meshInst.SetSurfaceOverrideMaterial(0, PsxVisualHelper.ConvertToPsxMaterial(current, _psxSurfaceShader, fallback));
        }
    }
}
