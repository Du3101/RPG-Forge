using Godot;
using RpgForge.Application.Abstractions;
using RpgForge.Domain.Characters;

namespace RpgForge.Presentation.Characters;

public partial class ModularCharacterView : Node3D
{
    private const string RigBasePath = "res://assets/packs/core-m0/models/humanoid_rig_base.glb";

    private IAssetCatalog? _catalog;
    private string _packResourceRoot = AppBootstrap.CorePackResourceRoot;
    private FaceTextureCompositor? _faceCompositor;
    private Shader? _psxSurfaceShader;
    private bool _usePsxShader;

    private Skeleton3D? _skeleton;
    private AnimationPlayer? _animationPlayer;
    private Node3D? _rigInstance;

    private MeshInstance3D? _silhouetteMesh;
    private MeshInstance3D? _headMesh;
    private MeshInstance3D? _upperMesh;
    private MeshInstance3D? _lowerMesh;
    private MeshInstance3D? _handsMesh;
    private MeshInstance3D? _feetMesh;

    private readonly Dictionary<string, BoneAttachment3D> _attachments = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Node3D> _activeAccessoryNodes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, PackedScene> _sceneCache = new(StringComparer.Ordinal);

    private CharacterAppearance? _lastAppearance;
    private CharacterPose _currentPose = CharacterPose.Idle;
    private bool _isHairHiddenByHeadwear;

    public int BoneCount => _skeleton?.GetBoneCount() ?? 0;
    public bool IsHairHiddenByHeadwear => _isHairHiddenByHeadwear;
    public string ActiveAnimationName => _animationPlayer?.CurrentAnimation ?? string.Empty;
    public bool IsAnimationPlaying => _animationPlayer?.IsPlaying() == true;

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

    public IReadOnlyList<string> GetAnimationNames() =>
        _animationPlayer?.GetAnimationList() ?? [];

    public int GetActiveAccessoryNodeCount() => _activeAccessoryNodes.Count;

    public int GetVisibleAccessoryNodeCount() =>
        _activeAccessoryNodes.Values.Count(n => n.Visible);

    public int GetActiveTriangleCount()
    {
        var total = 0;
        total += CountMeshTris(_silhouetteMesh);
        total += CountMeshTris(_headMesh);
        total += CountMeshTris(_upperMesh);
        total += CountMeshTris(_lowerMesh);
        total += CountMeshTris(_handsMesh);
        total += CountMeshTris(_feetMesh);
        foreach (var node in _activeAccessoryNodes.Values)
        {
            if (node.Visible)
            {
                total += CountRecursiveTris(node);
            }
        }

        return total;
    }

    public float GetLowestWorldY()
    {
        var found = false;
        var minY = float.MaxValue;
        AccumulateMinY(this, ref found, ref minY);
        return found ? minY : 0.0f;
    }

    public void Initialize(IAssetCatalog catalog, string packResourceRoot)
    {
        _catalog = catalog;
        _packResourceRoot = packResourceRoot.TrimEnd('/');
        _faceCompositor = new FaceTextureCompositor(catalog, _packResourceRoot);
        EnsureRigLoaded();
    }

    public void ApplyPsxShader(Shader psxSurfaceShader)
    {
        _psxSurfaceShader = psxSurfaceShader;
        _usePsxShader = true;
        if (_lastAppearance is not null)
        {
            ApplyAppearance(_lastAppearance, _currentPose);
        }
        else
        {
            ReapplyMaterialsRecursive(this, Colors.White);
        }
    }

    public void ApplyDocument(CharacterDocument document) =>
        ApplyAppearance(document.Appearance, document.PreferredPose);

    public void ApplyAppearance(CharacterAppearance appearance, CharacterPose pose)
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

        var colors = appearance.Colors;
        var skinColor = Color.FromHtml(colors.SkinHex.Value);
        var hairColor = Color.FromHtml(colors.HairHex.Value);
        var upperColor = Color.FromHtml(colors.UpperHex.Value);
        var lowerColor = Color.FromHtml(colors.LowerHex.Value);
        var handsColor = string.Equals(appearance.HandsPartId, CharacterAppearance.DefaultHandsPartId, StringComparison.Ordinal)
            ? skinColor
            : Color.FromHtml(colors.HandsHex.Value);
        var feetColor = Color.FromHtml(colors.FeetHex.Value);
        var accessoryColor = Color.FromHtml(colors.AccessoryHex.Value);

        // Uniform root scale anchored at (0, 0, 0) keeps feet grounded and accessories proportional.
        Position = Vector3.Zero;
        Scale = Vector3.One * appearance.HeightScale;

        var silDef = _catalog.GetSilhouettes().FirstOrDefault(s => s.IsCompatibleWith(appearance.SilhouetteId));
        var silRel = silDef?.TryResolveModelPath(appearance.SilhouetteId);
        ReplaceSegmentMesh(ref _silhouetteMesh, "SilhouetteMesh", silRel, skinColor);

        var headRel = _catalog.FindById(appearance.Face.HeadId)?.TryResolveModelPath(appearance.SilhouetteId);
        var composedFace = _faceCompositor?.Compose(appearance.Face, colors);
        ReplaceSegmentMesh(ref _headMesh, "HeadMesh", headRel, Colors.White, overrideTexture: composedFace);

        var upperRel = _catalog.FindById(appearance.UpperPartId)?.TryResolveModelPath(appearance.SilhouetteId);
        ReplaceSegmentMesh(ref _upperMesh, "UpperMesh", upperRel, upperColor);

        var lowerRel = _catalog.FindById(appearance.LowerPartId)?.TryResolveModelPath(appearance.SilhouetteId);
        ReplaceSegmentMesh(ref _lowerMesh, "LowerMesh", lowerRel, lowerColor);

        var handsRel = _catalog.FindById(appearance.HandsPartId)?.TryResolveModelPath(appearance.SilhouetteId);
        ReplaceSegmentMesh(ref _handsMesh, "HandsMesh", handsRel, handsColor);

        var feetRel = _catalog.FindById(appearance.FeetPartId)?.TryResolveModelPath(appearance.SilhouetteId);
        ReplaceSegmentMesh(ref _feetMesh, "FeetMesh", feetRel, feetColor);

        SyncAccessories(appearance, hairColor, accessoryColor);
        ApplyPose(pose);

        _lastAppearance = appearance;
        _currentPose = pose;
    }

    public void ApplyPose(CharacterPose pose)
    {
        _currentPose = pose;
        if (_animationPlayer is null)
        {
            return;
        }

        var animName = pose.ToString();
        if (!_animationPlayer.HasAnimation(animName))
        {
            animName = CharacterPose.Idle.ToString();
        }

        if (!_animationPlayer.HasAnimation(animName))
        {
            return;
        }

        var anim = _animationPlayer.GetAnimation(animName);
        if (anim is not null)
        {
            anim.LoopMode = pose is CharacterPose.Idle or CharacterPose.Walk
                ? Animation.LoopModeEnum.Linear
                : Animation.LoopModeEnum.None;
        }

        if (!string.Equals(_animationPlayer.CurrentAnimation, animName, StringComparison.Ordinal) || !_animationPlayer.IsPlaying())
        {
            _animationPlayer.Play(animName);
            _animationPlayer.Advance(0.0);
        }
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

        var helperMesh = FindFirst<MeshInstance3D>(_rigInstance);
        if (helperMesh is not null)
        {
            helperMesh.Visible = false;
        }

        ApplyPose(CharacterPose.Idle);
    }

    private void ReplaceSegmentMesh(
        ref MeshInstance3D? targetSlot,
        string nodeName,
        string? relativeModelPath,
        Color tintColor,
        Texture2D? overrideTexture = null)
    {
        if (targetSlot is not null)
        {
            var currentPath = targetSlot.GetMeta("rel_path", string.Empty).AsString();
            if (string.Equals(currentPath, relativeModelPath ?? string.Empty, StringComparison.Ordinal))
            {
                var baseTex = overrideTexture ?? targetSlot.GetMeta("base_tex").Obj as Texture2D;
                targetSlot.SetSurfaceOverrideMaterial(0, BuildConfiguredMaterial(baseTex, tintColor));
                return;
            }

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
        Texture2D? extractedTex = ExtractTexture(originalMaterial);
        tempInstance.QueueFree();

        var segment = new MeshInstance3D
        {
            Name = nodeName,
            Mesh = meshCopy,
            Skin = skinCopy
        };
        segment.SetMeta("rel_path", relativeModelPath);
        if (extractedTex is not null)
        {
            segment.SetMeta("base_tex", extractedTex);
        }

        _skeleton.AddChild(segment);
        segment.Skeleton = new NodePath("..");
        segment.SetSurfaceOverrideMaterial(0, BuildConfiguredMaterial(overrideTexture ?? extractedTex, tintColor));

        targetSlot = segment;
    }

    private void SyncAccessories(CharacterAppearance appearance, Color hairColor, Color accessoryColor)
    {
        if (_skeleton is null || _catalog is null)
        {
            return;
        }

        var desired = new HashSet<string>(appearance.ActiveAccessoryIds, StringComparer.Ordinal);
        _isHairHiddenByHeadwear = appearance.ActiveAccessoryIds.Any(id =>
        {
            var d = _catalog.FindById(id);
            return d is not null && string.Equals(d.Slot, AccessorySlot.Headwear.ToWireValue(), StringComparison.Ordinal) && d.HidesHair;
        });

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

        foreach (var accId in appearance.ActiveAccessoryIds)
        {
            var def = _catalog.FindById(accId);
            if (def is null || string.IsNullOrWhiteSpace(def.AttachBone))
            {
                continue;
            }

            var isHairSlot = string.Equals(def.Slot, AccessorySlot.Hair.ToWireValue(), StringComparison.Ordinal);
            var tint = isHairSlot ? hairColor : accessoryColor;

            if (!_activeAccessoryNodes.TryGetValue(accId, out var accInstance))
            {
                var relPath = def.TryResolveModelPath(appearance.SilhouetteId);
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

                accInstance = packed.Instantiate<Node3D>();
                accInstance.Name = $"Acc_{accId.Replace('.', '_')}";
                accInstance.Transform = Transform3D.Identity;
                attachment.AddChild(accInstance);
                _activeAccessoryNodes[accId] = accInstance;
            }

            // Preserve selected hair node in tree & selection, toggling only visibility when headwear hidesHair=true.
            accInstance.Visible = !(isHairSlot && _isHairHiddenByHeadwear);
            ReapplyMaterialsRecursive(accInstance, tint);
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

    private void ReapplyMaterialsRecursive(Node root, Color tintColor)
    {
        if (root is MeshInstance3D meshInst && meshInst.Mesh is not null)
        {
            var surfaceCount = meshInst.Mesh.GetSurfaceCount();
            for (var s = 0; s < surfaceCount; s++)
            {
                var current = meshInst.GetSurfaceOverrideMaterial(s) ?? meshInst.Mesh.SurfaceGetMaterial(s);
                var tex = ExtractTexture(current);
                meshInst.SetSurfaceOverrideMaterial(s, BuildConfiguredMaterial(tex, tintColor));
            }
        }

        foreach (var child in root.GetChildren())
        {
            ReapplyMaterialsRecursive(child, tintColor);
        }
    }

    private Material BuildConfiguredMaterial(Texture2D? texture, Color tintColor)
    {
        if (_usePsxShader && _psxSurfaceShader is not null)
        {
            var mat = new ShaderMaterial { Shader = _psxSurfaceShader };
            if (texture is not null)
            {
                mat.SetShaderParameter("albedo_texture", texture);
            }

            mat.SetShaderParameter("albedo_color", tintColor);
            return mat;
        }

        return new StandardMaterial3D
        {
            AlbedoTexture = texture,
            AlbedoColor = tintColor,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            Roughness = 0.85f,
            MetallicSpecular = 0.15f
        };
    }

    private static Texture2D? ExtractTexture(Material? source)
    {
        if (source is StandardMaterial3D std)
        {
            return std.AlbedoTexture;
        }

        if (source is ShaderMaterial sm && sm.GetShaderParameter("albedo_texture").Obj is Texture2D tex)
        {
            return tex;
        }

        return null;
    }

    private static int CountMeshTris(MeshInstance3D? inst)
    {
        if (inst?.Mesh is null || !inst.Visible)
        {
            return 0;
        }

        var tris = 0;
        for (var s = 0; s < inst.Mesh.GetSurfaceCount(); s++)
        {
            var arr = inst.Mesh.SurfaceGetArrays(s);
            if (arr.Count > (int)Mesh.ArrayType.Index && arr[(int)Mesh.ArrayType.Index].VariantType == Variant.Type.PackedInt32Array)
            {
                tris += arr[(int)Mesh.ArrayType.Index].AsInt32Array().Length / 3;
            }
            else if (arr.Count > (int)Mesh.ArrayType.Vertex && arr[(int)Mesh.ArrayType.Vertex].VariantType == Variant.Type.PackedVector3Array)
            {
                tris += arr[(int)Mesh.ArrayType.Vertex].AsVector3Array().Length / 3;
            }
        }

        return tris;
    }

    private static int CountRecursiveTris(Node root)
    {
        var total = root is MeshInstance3D mi ? CountMeshTris(mi) : 0;
        foreach (var child in root.GetChildren())
        {
            total += CountRecursiveTris(child);
        }

        return total;
    }

    private static void AccumulateMinY(Node node, ref bool found, ref float minY)
    {
        if (node is MeshInstance3D mi && mi.Visible && mi.Mesh is not null && mi.Name != "RigAnchor")
        {
            var aabb = mi.GetAabb();
            var xform = mi.GlobalTransform;
            for (var ix = 0; ix < 2; ix++)
            for (var iy = 0; iy < 2; iy++)
            for (var iz = 0; iz < 2; iz++)
            {
                var corner = aabb.Position + new Vector3(aabb.Size.X * ix, aabb.Size.Y * iy, aabb.Size.Z * iz);
                var world = xform * corner;
                if (!found || world.Y < minY)
                {
                    found = true;
                    minY = world.Y;
                }
            }
        }

        foreach (var child in node.GetChildren())
        {
            AccumulateMinY(child, ref found, ref minY);
        }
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
