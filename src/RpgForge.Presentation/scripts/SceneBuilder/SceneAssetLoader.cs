using Godot;
using RpgForge.Application.Abstractions;
using RpgForge.Domain.Assets;
using RpgForge.Domain.Scenes;
using RpgForge.Presentation.Viewport;

namespace RpgForge.Presentation.SceneBuilder;

public sealed class SceneAssetLoader
{
    private readonly IAssetCatalog _catalog;
    private readonly IProjectImportService? _importService;
    private readonly IProjectImportRepository? _importRepository;
    private readonly Func<string?> _projectDirectoryProvider;
    private readonly Shader _psxSurfaceShader;

    private readonly Dictionary<string, PackedScene?> _internalCache = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Node3D?> _externalTemplateCache = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Texture2D?> _thumbnailCache = new(StringComparer.Ordinal);

    public SceneAssetLoader(
        IAssetCatalog catalog,
        Shader psxSurfaceShader,
        IProjectImportService? importService = null,
        IProjectImportRepository? importRepository = null,
        Func<string?>? projectDirectoryProvider = null)
    {
        _catalog = catalog;
        _psxSurfaceShader = psxSurfaceShader;
        _importService = importService;
        _importRepository = importRepository;
        _projectDirectoryProvider = projectDirectoryProvider ?? (() => null);
    }

    public void ClearExternalCache()
    {
        foreach (var template in _externalTemplateCache.Values)
        {
            template?.QueueFree();
        }

        _externalTemplateCache.Clear();
    }

    public void InvalidateExternalAsset(Guid importId)
    {
        var key = importId.ToString("D");
        if (_externalTemplateCache.Remove(key, out var existing))
        {
            existing?.QueueFree();
        }
    }

    public Texture2D? LoadThumbnail(string assetId)
    {
        if (_thumbnailCache.TryGetValue(assetId, out var cached))
        {
            return cached;
        }

        var diskPath = _catalog.ResolveThumbnailPath(assetId);
        if (string.IsNullOrWhiteSpace(diskPath) || !File.Exists(diskPath))
        {
            _thumbnailCache[assetId] = null;
            return null;
        }

        try
        {
            var img = new Image();
            if (img.Load(diskPath) != Error.Ok)
            {
                _thumbnailCache[assetId] = null;
                return null;
            }

            var tex = ImageTexture.CreateFromImage(img);
            _thumbnailCache[assetId] = tex;
            return tex;
        }
        catch
        {
            _thumbnailCache[assetId] = null;
            return null;
        }
    }

    public (Node3D Instance, bool IsMissing, AssetDefinition? Definition) InstantiateSceneObject(SceneObject obj)
    {
        if (obj.AssetSource == SceneAssetSource.InternalCatalog)
        {
            var def = _catalog.FindById(obj.AssetId);
            if (def is null)
            {
                return (CreateMissingAssetMarker(obj.Id), true, null);
            }

            var template = LoadInternalPackedScene(obj.AssetId);
            if (template is null)
            {
                return (CreateMissingAssetMarker(obj.Id), true, def);
            }

            if (template.Instantiate() is not Node3D instance)
            {
                return (CreateMissingAssetMarker(obj.Id), true, def);
            }

            PsxVisualHelper.ApplyPsxShaderRecursive(instance, _psxSurfaceShader, new Color(0.75f, 0.75f, 0.78f));
            ApplyDoorPreviewRotation(instance, obj.InteractiveState?.DefaultDoorOpen == true);
            return (instance, false, def);
        }

        // External project import (.glb / .gltf)
        var (extNode, found) = InstantiateImportedModel(obj.AssetId);
        if (!found || extNode is null)
        {
            return (CreateMissingAssetMarker(obj.Id), true, null);
        }

        return (extNode, false, null);
    }

    public (Node3D? Instance, bool Found) InstantiateImportedModel(string importIdString)
    {
        if (_importService is null || _importRepository is null ||
            !Guid.TryParse(importIdString, out var importId))
        {
            return (null, false);
        }

        var dir = _projectDirectoryProvider();
        if (string.IsNullOrWhiteSpace(dir))
        {
            return (null, false);
        }

        var meta = _importService.CurrentItems.FirstOrDefault(i => i.Id == importId);
        if (meta is null)
        {
            return (null, false);
        }

        var diskPath = _importRepository.ResolveModelDiskPath(dir, meta);
        if (string.IsNullOrWhiteSpace(diskPath) || !File.Exists(diskPath))
        {
            return (null, false);
        }

        if (!_externalTemplateCache.TryGetValue(importIdString, out var template) || template is null)
        {
            template = LoadExternalGltfTemplate(diskPath);
            _externalTemplateCache[importIdString] = template;
        }

        if (template is null)
        {
            return (null, false);
        }

        var wrapper = new Node3D();
        if (template.Duplicate() is not Node3D clone)
        {
            return (null, false);
        }

        wrapper.AddChild(clone);
        ApplyImportPostProcessing(clone, meta);
        return (wrapper, true);
    }

    public Node3D? InstantiateCreaturePreview(string assetId, bool isProjectImport)
    {
        if (isProjectImport)
        {
            var (inst, found) = InstantiateImportedModel(assetId);
            return found ? inst : null;
        }

        var scene = LoadInternalPackedScene(assetId);
        if (scene?.Instantiate() is not Node3D node)
        {
            return null;
        }

        PsxVisualHelper.ApplyPsxShaderRecursive(node, _psxSurfaceShader, new Color(0.75f, 0.75f, 0.78f));
        return node;
    }

    public static void ApplyDoorPreviewRotation(Node root, bool isOpen)
    {
        var pivot = FindNodeByNameContains(root, "DoorPivot");
        if (pivot is Node3D pivot3D)
        {
            pivot3D.RotationDegrees = new Vector3(0.0f, isOpen ? 85.0f : 0.0f, 0.0f);
        }
    }

    public static Node3D CreateMissingAssetMarker(Guid objectId)
    {
        var root = new Node3D { Name = $"Missing_{objectId:N}" };
        var box = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(1.0f, 1.0f, 1.0f) },
            Position = new Vector3(0.0f, 0.5f, 0.0f),
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.95f, 0.25f, 0.65f),
                EmissionEnabled = true,
                Emission = new Color(0.85f, 0.15f, 0.55f),
                EmissionEnergyMultiplier = 0.6f,
                Roughness = 0.85f
            }
        };
        root.AddChild(box);
        return root;
    }

    public static Aabb ComputeCombinedLocalAabb(Node3D root)
    {
        var hasAny = false;
        var combined = new Aabb();
        AccumulateAabb(root, Transform3D.Identity, ref combined, ref hasAny);
        return hasAny ? combined : new Aabb(new Vector3(-0.5f, 0.0f, -0.5f), new Vector3(1.0f, 1.0f, 1.0f));
    }

    private PackedScene? LoadInternalPackedScene(string assetId)
    {
        if (_internalCache.TryGetValue(assetId, out var cached))
        {
            return cached;
        }

        var def = _catalog.FindById(assetId);
        var packRoot = _catalog.ResolvePackRoot(assetId);
        if (def is null || string.IsNullOrWhiteSpace(packRoot) || string.IsNullOrWhiteSpace(def.ModelRelativePath))
        {
            _internalCache[assetId] = null;
            return null;
        }

        var fullDisk = Path.Combine(packRoot, def.ModelRelativePath.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(fullDisk))
        {
            _internalCache[assetId] = null;
            return null;
        }

        var resPath = ProjectSettings.LocalizePath(fullDisk);
        PackedScene? packed = null;
        if (resPath.StartsWith("res://", StringComparison.OrdinalIgnoreCase) && ResourceLoader.Exists(resPath))
        {
            packed = ResourceLoader.Load<PackedScene>(resPath);
        }

        _internalCache[assetId] = packed;
        return packed;
    }

    private static Node3D? LoadExternalGltfTemplate(string diskPath)
    {
        try
        {
            var gltf = new GltfDocument();
            var state = new GltfState();
            var err = gltf.AppendFromFile(diskPath, state);
            if (err != Error.Ok)
            {
                return null;
            }

            return gltf.GenerateScene(state) as Node3D;
        }
        catch
        {
            return null;
        }
    }

    private void ApplyImportPostProcessing(Node3D modelNode, ImportedAssetDefinition meta)
    {
        modelNode.Scale = Vector3.One * meta.InitialScale;

        if (meta.AlignPivotToGround)
        {
            var bounds = ComputeCombinedLocalAabb(modelNode);
            var centerX = bounds.Position.X + bounds.Size.X * 0.5f;
            var centerZ = bounds.Position.Z + bounds.Size.Z * 0.5f;
            var minY = bounds.Position.Y;
            modelNode.Position = new Vector3(-centerX, -minY, -centerZ);
        }

        if (meta.FinishMode == ImportedAssetFinishMode.ApplyPsxModernized)
        {
            PsxVisualHelper.ApplyPsxShaderRecursive(modelNode, _psxSurfaceShader, Colors.White);
        }
    }

    private static void AccumulateAabb(Node node, Transform3D parentTransform, ref Aabb combined, ref bool hasAny)
    {
        var current = parentTransform;
        if (node is Node3D n3)
        {
            current = parentTransform * n3.Transform;
        }

        if (node is MeshInstance3D meshInst && meshInst.Mesh is not null)
        {
            var local = meshInst.GetAabb();
            var world = current * local;
            combined = hasAny ? combined.Merge(world) : world;
            hasAny = true;
        }

        foreach (var child in node.GetChildren())
        {
            AccumulateAabb(child, current, ref combined, ref hasAny);
        }
    }

    private static Node? FindNodeByNameContains(Node node, string token)
    {
        if (node.Name.ToString().Contains(token, StringComparison.OrdinalIgnoreCase))
        {
            return node;
        }

        foreach (var child in node.GetChildren())
        {
            var found = FindNodeByNameContains(child, token);
            if (found is not null)
            {
                return found;
            }
        }

        return null;
    }
}
