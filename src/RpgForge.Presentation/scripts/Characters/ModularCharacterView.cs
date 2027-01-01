using Godot;
using RpgForge.Application.Abstractions;
using RpgForge.Domain.Characters;

namespace RpgForge.Presentation.Characters;

public partial class ModularCharacterView : Node3D
{
    private const string RigBasePath = "res://assets/packs/core-m0/models/humanoid_rig_base.glb";
    private const string IdleAnimationName = "Idle";

    private IAssetCatalog? _catalog;
    private string _packResourceRoot = AppBootstrap.CorePackResourceRoot;
    private Shader? _psxSurfaceShader;
    private bool _usePsxShader;

    private Skeleton3D? _skeleton;
    private AnimationPlayer? _animationPlayer;
    private Node3D? _rigInstance;

    private MeshInstance3D? _silhouetteMesh;
    private MeshInstance3D? _upperMesh;
    private MeshInstance3D? _lowerMesh;
    private readonly Dictionary<string, BoneAttachment3D> _attachments = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Node3D> _activeAccessoryNodes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, PackedScene> _sceneCache = new(StringComparer.Ordinal);

    private ModularCharacterConfig? _lastConfig;

    public int BoneCount => _skeleton?.GetBoneCount() ?? 0;
    public bool IsIdlePlaying => _animationPlayer?.IsPlaying() == true &&
                                 string.Equals(_animationPlayer.CurrentAnimation, IdleAnimationName, StringComparison.Ordinal);

    public IReadOnlyList<string> GetBoneNames()
    {
        if (_skeleton is null)
        {
            return [];
        }

        var names = new List<string>(_skeleton.GetBoneCount());
        for (var i = 0; i < _skeleton.GetBoneCount(); i++)
        {
            names.Add(_skeleton.GetBoneName(i));
        }

        return names;
    }

    public int GetActiveMeshCount() =>
        (_silhouetteMesh is not null ? 1 : 0) +
        (_upperMesh is not null ? 1 : 0) +
        (_lowerMesh is not null ? 1 : 0);

    public int GetActiveAccessoryCount() => _activeAccessoryNodes.Count;

    public void Initialize(IAssetCatalog catalog, string packResourceRoot)
    {
        _catalog = catalog;
        _packResourceRoot = packResourceRoot.TrimEnd('/');
        EnsureRigLoaded();
    }

    public void ApplyPsxShader(Shader psxSurfaceShader)
    {
        _psxSurfaceShader = psxSurfaceShader;
        _usePsxShader = true;
        ReapplyMaterialsRecursive(this);
    }

    public void ApplyConfig(ModularCharacterConfig config)
    {
        if (_catalog is null)
        {
            return;
        }

        EnsureRigLoaded();
        if (_skeleton is null)
        {
            return;
        }

        var silDef = _catalog.GetSilhouettes().FirstOrDefault(s => s.IsCompatibleWith(config.SilhouetteId));
        var silRel = silDef?.TryResolveModelPath(config.SilhouetteId);
        ReplaceSegmentMesh(ref _silhouetteMesh, "SilhouetteMesh", silRel);

        var upperRel = _catalog.FindById(config.UpperPartId)?.TryResolveModelPath(config.SilhouetteId);
        ReplaceSegmentMesh(ref _upperMesh, "UpperMesh", upperRel);

        var lowerRel = _catalog.FindById(config.LowerPartId)?.TryResolveModelPath(config.SilhouetteId);
        ReplaceSegmentMesh(ref _lowerMesh, "LowerMesh", lowerRel);

        SyncAccessories(config);
        _lastConfig = config;
    }

    private void EnsureRigLoaded()
    {
        if (_skeleton is not null)
        {
            return;
        }

        var rigScene = LoadPackedScene(RigBasePath);
        if (rigScene is null)
        {
            GD.PushError($"Failed to load humanoid rig base: {RigBasePath}");
            return;
        }

        _rigInstance = rigScene.Instantiate<Node3D>();
        _rigInstance.Name = "RigBase";
        AddChild(_rigInstance);

        _skeleton = FindFirst<Skeleton3D>(_rigInstance);
        _animationPlayer = FindFirst<AnimationPlayer>(_rigInstance);

        // Hide tiny root helper mesh while keeping Skeleton3D + Skin active.
        var helperMesh = FindFirst<MeshInstance3D>(_rigInstance);
        if (helperMesh is not null)
        {
            helperMesh.Visible = false;
        }

        if (_animationPlayer is not null && _animationPlayer.HasAnimation(IdleAnimationName))
        {
            var anim = _animationPlayer.GetAnimation(IdleAnimationName);
            if (anim is not null)
            {
                anim.LoopMode = Animation.LoopModeEnum.Linear;
            }

            _animationPlayer.Play(IdleAnimationName);
        }
        else
        {
            GD.PushWarning($"Animation '{IdleAnimationName}' not found on {RigBasePath}");
        }
    }

    private void ReplaceSegmentMesh(ref MeshInstance3D? targetSlot, string nodeName, string? relativeModelPath)
    {
        if (targetSlot is not null)
        {
            targetSlot.GetParent()?.RemoveChild(targetSlot);
            targetSlot.QueueFree();
            targetSlot = null;
        }

        if (_skeleton is null || string.IsNullOrWhiteSpace(relativeModelPath))
        {
            return;
        }

        var resPath = $"{_packResourceRoot}/{relativeModelPath.Replace('\\', '/')}";
        var packed = LoadPackedScene(resPath);
        if (packed is null)
        {
            GD.PushError($"Failed to load modular segment: {resPath}");
            return;
        }

        var tempInstance = packed.Instantiate<Node3D>();
        var sourceMesh = FindFirst<MeshInstance3D>(tempInstance);
        if (sourceMesh is null || sourceMesh.Mesh is null)
        {
            tempInstance.QueueFree();
            GD.PushError($"Segment GLB has no MeshInstance3D: {resPath}");
            return;
        }

        var meshCopy = sourceMesh.Mesh;
        var skinCopy = sourceMesh.Skin;
        var originalMaterial = sourceMesh.GetActiveMaterial(0);
        tempInstance.QueueFree();

        var segment = new MeshInstance3D
        {
            Name = nodeName,
            Mesh = meshCopy,
            Skin = skinCopy
        };

        _skeleton.AddChild(segment);
        segment.Skeleton = new NodePath("..");
        segment.SetSurfaceOverrideMaterial(0, BuildConfiguredMaterial(originalMaterial));

        targetSlot = segment;
    }

    private void SyncAccessories(ModularCharacterConfig config)
    {
        if (_skeleton is null || _catalog is null)
        {
            return;
        }

        var desired = new HashSet<string>(config.ActiveAccessoryIds, StringComparer.Ordinal);

        // Remove accessories no longer active.
        foreach (var existingId in _activeAccessoryNodes.Keys.ToList())
        {
            if (!desired.Contains(existingId))
            {
                var node = _activeAccessoryNodes[existingId];
                node.GetParent()?.RemoveChild(node);
                node.QueueFree();
                _activeAccessoryNodes.Remove(existingId);
            }
        }

        // Attach newly requested accessories cleanly to canonical bones.
        foreach (var accId in config.ActiveAccessoryIds)
        {
            if (_activeAccessoryNodes.ContainsKey(accId))
            {
                continue;
            }

            var def = _catalog.FindById(accId);
            if (def is null || string.IsNullOrWhiteSpace(def.AttachBone))
            {
                continue;
            }

            var relPath = def.TryResolveModelPath(config.SilhouetteId);
            if (string.IsNullOrWhiteSpace(relPath))
            {
                continue;
            }

            var resPath = $"{_packResourceRoot}/{relPath.Replace('\\', '/')}";
            var packed = LoadPackedScene(resPath);
            if (packed is null)
            {
                GD.PushError($"Failed to load accessory: {resPath}");
                continue;
            }

            var attachment = GetOrCreateBoneAttachment(def.AttachBone);
            if (attachment is null)
            {
                continue;
            }

            var accInstance = packed.Instantiate<Node3D>();
            accInstance.Name = $"Acc_{accId.Replace('.', '_')}";
            accInstance.Transform = Transform3D.Identity;
            attachment.AddChild(accInstance);
            ReapplyMaterialsRecursive(accInstance);

            _activeAccessoryNodes[accId] = accInstance;
        }
    }

    private BoneAttachment3D? GetOrCreateBoneAttachment(string boneName)
    {
        if (_skeleton is null)
        {
            return null;
        }

        if (_attachments.TryGetValue(boneName, out var existing))
        {
            return existing;
        }

        var boneIndex = _skeleton.FindBone(boneName);
        if (boneIndex < 0)
        {
            GD.PushError($"Canonical bone not found on Skeleton3D: {boneName}");
            return null;
        }

        var attachment = new BoneAttachment3D
        {
            Name = $"Attach_{boneName.Replace('.', '_')}",
            BoneName = boneName,
            BoneIdx = boneIndex
        };

        _skeleton.AddChild(attachment);
        _attachments[boneName] = attachment;
        return attachment;
    }

    private void ReapplyMaterialsRecursive(Node root)
    {
        if (root is MeshInstance3D meshInst && meshInst.Mesh is not null && meshInst.Visible)
        {
            var surfaceCount = meshInst.Mesh.GetSurfaceCount();
            for (var s = 0; s < surfaceCount; s++)
            {
                var current = meshInst.GetSurfaceOverrideMaterial(s) ?? meshInst.Mesh.SurfaceGetMaterial(s);
                meshInst.SetSurfaceOverrideMaterial(s, BuildConfiguredMaterial(current));
            }
        }

        foreach (var child in root.GetChildren())
        {
            ReapplyMaterialsRecursive(child);
        }
    }

    private Material BuildConfiguredMaterial(Material? source)
    {
        Texture2D? texture = null;
        Color color = Colors.White;

        if (source is StandardMaterial3D std)
        {
            texture = std.AlbedoTexture;
            color = std.AlbedoColor;
        }
        else if (source is ShaderMaterial existingShader)
        {
            if (existingShader.GetShaderParameter("albedo_texture").Obj is Texture2D existingTex)
            {
                texture = existingTex;
            }

            if (existingShader.GetShaderParameter("albedo_color").VariantType == Variant.Type.Color)
            {
                color = existingShader.GetShaderParameter("albedo_color").AsColor();
            }
        }

        if (_usePsxShader && _psxSurfaceShader is not null)
        {
            var mat = new ShaderMaterial { Shader = _psxSurfaceShader };
            if (texture is not null)
            {
                mat.SetShaderParameter("albedo_texture", texture);
            }

            mat.SetShaderParameter("albedo_color", color);
            return mat;
        }

        // Initial US2 baseline material keeps US2 independent of US3 shaders.
        return new StandardMaterial3D
        {
            AlbedoTexture = texture,
            AlbedoColor = color,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            Roughness = 0.85f,
            MetallicSpecular = 0.15f
        };
    }

    private PackedScene? LoadPackedScene(string resPath)
    {
        if (_sceneCache.TryGetValue(resPath, out var cached))
        {
            return cached;
        }

        if (!ResourceLoader.Exists(resPath))
        {
            return null;
        }

        var scene = GD.Load<PackedScene>(resPath);
        if (scene is not null)
        {
            _sceneCache[resPath] = scene;
        }

        return scene;
    }

    private static T? FindFirst<T>(Node root) where T : class
    {
        if (root is T match)
        {
            return match;
        }

        foreach (var child in root.GetChildren())
        {
            var found = FindFirst<T>(child);
            if (found is not null)
            {
                return found;
            }
        }

        return null;
    }
}
