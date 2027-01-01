using System.Text.Json;
using System.Text.RegularExpressions;
using RpgForge.Application.Abstractions;
using RpgForge.Domain.Assets;
using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;
using RpgForge.Domain.Scenes;
using RpgForge.Infrastructure.Persistence;

namespace RpgForge.Infrastructure.Assets;

public sealed class JsonAssetCatalog : IAssetCatalog
{
    private static readonly Regex PackIdRegex = new(@"^[a-z0-9][a-z0-9_-]{1,63}$", RegexOptions.Compiled);
    private static readonly Regex SemVerRegex = new(@"^\d+\.\d+\.\d+$", RegexOptions.Compiled);
    private static readonly Regex AssetIdRegex = new(@"^[a-z0-9][a-z0-9._-]{2,99}$", RegexOptions.Compiled);
    private static readonly Regex TagRegex = new(@"^[a-z0-9_-]+$", RegexOptions.Compiled);
    private static readonly HashSet<string> ValidBones = new(StringComparer.Ordinal) { "Head", "Chest", "Hand.R" };

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = false,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        AllowTrailingCommas = false
    };

    private readonly Dictionary<string, AssetDefinition> _byId;
    private readonly Dictionary<string, string> _packRootByAssetId;
    private readonly List<AssetDefinition> _assets;
    private readonly List<AppearancePresetDefinition> _presets;

    public IReadOnlyList<AssetPackManifest> Manifests { get; }
    public AssetPackManifest Manifest => Manifests[0];
    public string PackRootDirectory { get; }

    private JsonAssetCatalog(
        IReadOnlyList<AssetPackManifest> manifests,
        IReadOnlyList<(AssetDefinition Asset, string PackRoot)> entries,
        IReadOnlyList<AppearancePresetDefinition> presets,
        string primaryPackRoot)
    {
        Manifests = manifests;
        PackRootDirectory = Path.GetFullPath(primaryPackRoot);
        _assets = entries.Select(e => e.Asset).ToList();
        _byId = _assets.ToDictionary(a => a.Id, StringComparer.Ordinal);
        _packRootByAssetId = entries.ToDictionary(e => e.Asset.Id, e => Path.GetFullPath(e.PackRoot), StringComparer.Ordinal);
        _presets = presets.ToList();
    }

    public static Result<JsonAssetCatalog> LoadFromFile(string manifestPath)
    {
        if (string.IsNullOrWhiteSpace(manifestPath) || !File.Exists(manifestPath))
        {
            return Result<JsonAssetCatalog>.Failure(ErrorCode.CatalogLoadFailed, "manifest_missing");
        }

        try
        {
            var json = File.ReadAllText(manifestPath, AtomicFileWriter.Utf8NoBom);
            var rootDirectory = Path.GetDirectoryName(Path.GetFullPath(manifestPath)) ?? string.Empty;
            return LoadFromJson(json, rootDirectory);
        }
        catch (Exception)
        {
            return Result<JsonAssetCatalog>.Failure(ErrorCode.CatalogLoadFailed, "manifest_read_error");
        }
    }

    public static Result<JsonAssetCatalog> LoadFromPacksDirectory(string packsRootDirectory)
    {
        if (string.IsNullOrWhiteSpace(packsRootDirectory) || !Directory.Exists(packsRootDirectory))
        {
            return Result<JsonAssetCatalog>.Failure(ErrorCode.CatalogLoadFailed, "packs_dir_missing");
        }

        var manifestPaths = Directory.GetDirectories(packsRootDirectory)
            .OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)
            .Select(dir => Path.Combine(dir, "pack.json"))
            .Where(File.Exists)
            .ToArray();

        if (manifestPaths.Length == 0)
        {
            return Result<JsonAssetCatalog>.Failure(ErrorCode.CatalogLoadFailed, "manifest_missing");
        }

        var manifests = new List<AssetPackManifest>();
        var entries = new List<(AssetDefinition Asset, string PackRoot)>();
        var presets = new List<AppearancePresetDefinition>();
        var seenAssetIds = new HashSet<string>(StringComparer.Ordinal);
        var seenPresetIds = new HashSet<string>(StringComparer.Ordinal);
        string? primaryRoot = null;

        foreach (var path in manifestPaths)
        {
            var loaded = LoadFromFile(path);
            if (!loaded.IsSuccess)
            {
                return loaded;
            }

            var pack = loaded.Value!;
            primaryRoot ??= pack.PackRootDirectory;
            manifests.Add(pack.Manifest);

            foreach (var asset in pack._assets)
            {
                if (!seenAssetIds.Add(asset.Id))
                {
                    return Result<JsonAssetCatalog>.Failure(ErrorCode.CatalogLoadFailed, "duplicate_asset_id");
                }

                entries.Add((asset, pack.PackRootDirectory));
            }

            foreach (var preset in pack._presets)
            {
                if (!seenPresetIds.Add(preset.Id))
                {
                    return Result<JsonAssetCatalog>.Failure(ErrorCode.CatalogLoadFailed, "duplicate_preset_id");
                }

                presets.Add(preset);
            }
        }

        return Result<JsonAssetCatalog>.Success(new JsonAssetCatalog(manifests, entries, presets, primaryRoot!));
    }

    public static Result<JsonAssetCatalog> LoadFromJson(string json, string packRootDirectory)
    {
        if (string.IsNullOrWhiteSpace(json) || string.IsNullOrWhiteSpace(packRootDirectory))
        {
            return Result<JsonAssetCatalog>.Failure(ErrorCode.CatalogLoadFailed);
        }

        RawManifest? raw;
        try
        {
            raw = JsonSerializer.Deserialize<RawManifest>(json, SerializerOptions);
        }
        catch (JsonException)
        {
            return Result<JsonAssetCatalog>.Failure(ErrorCode.CatalogLoadFailed, "invalid_json");
        }

        if (raw is null || raw.schemaVersion != AssetPackManifest.CurrentSchemaVersion)
        {
            return Result<JsonAssetCatalog>.Failure(ErrorCode.CatalogLoadFailed, "schema_version");
        }

        if (string.IsNullOrWhiteSpace(raw.packId) || !PackIdRegex.IsMatch(raw.packId) ||
            string.IsNullOrWhiteSpace(raw.packVersion) || !SemVerRegex.IsMatch(raw.packVersion) ||
            string.IsNullOrWhiteSpace(raw.displayNameKey) ||
            string.IsNullOrWhiteSpace(raw.license) ||
            raw.assets is null || raw.assets.Count == 0)
        {
            return Result<JsonAssetCatalog>.Failure(ErrorCode.CatalogLoadFailed, "manifest_fields");
        }

        if (raw.rigContractVersion is not null && !SemVerRegex.IsMatch(raw.rigContractVersion))
        {
            return Result<JsonAssetCatalog>.Failure(ErrorCode.CatalogLoadFailed, "rig_contract_version");
        }

        var definitions = new List<AssetDefinition>(raw.assets.Count);
        var entries = new List<(AssetDefinition Asset, string PackRoot)>(raw.assets.Count);
        var seenIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (var item in raw.assets)
        {
            var validated = ValidateAsset(item);
            if (!validated.IsSuccess)
            {
                return Result<JsonAssetCatalog>.Failure(validated.Error!);
            }

            if (!seenIds.Add(validated.Value!.Id))
            {
                return Result<JsonAssetCatalog>.Failure(ErrorCode.CatalogLoadFailed, "duplicate_asset_id");
            }

            definitions.Add(validated.Value);
            entries.Add((validated.Value, packRootDirectory));
        }

        var presets = new List<AppearancePresetDefinition>();
        var seenPresetIds = new HashSet<string>(StringComparer.Ordinal);
        if (raw.presets is not null)
        {
            foreach (var rawPreset in raw.presets)
            {
                var validatedPreset = ValidatePreset(rawPreset);
                if (!validatedPreset.IsSuccess)
                {
                    return Result<JsonAssetCatalog>.Failure(validatedPreset.Error!);
                }

                if (!seenPresetIds.Add(validatedPreset.Value!.Id))
                {
                    return Result<JsonAssetCatalog>.Failure(ErrorCode.CatalogLoadFailed, "duplicate_preset_id");
                }

                presets.Add(validatedPreset.Value);
            }
        }

        var manifest = new AssetPackManifest(
            raw.schemaVersion,
            raw.packId,
            raw.packVersion,
            raw.displayNameKey,
            raw.license,
            raw.rigContractVersion,
            definitions,
            presets);

        return Result<JsonAssetCatalog>.Success(new JsonAssetCatalog([manifest], entries, presets, packRootDirectory));
    }

    public IReadOnlyList<AssetDefinition> GetSilhouettes() =>
        _assets.Where(a => a.Category == AssetCategory.CharacterSilhouette).ToArray();

    public IReadOnlyList<AssetDefinition> GetHeads(string silhouetteId) =>
        _assets
            .Where(a => a.Category == AssetCategory.CharacterHead && a.IsCompatibleWith(silhouetteId))
            .ToArray();

    public IReadOnlyList<AssetDefinition> GetFaceLayers(FaceLayerCategory category)
    {
        var wireSlot = category.ToWireValue();
        return _assets
            .Where(a => a.Category == AssetCategory.FaceLayer && string.Equals(a.Slot, wireSlot, StringComparison.Ordinal))
            .ToArray();
    }

    public IReadOnlyList<AssetDefinition> GetSegments(ModularSlot slot, string silhouetteId)
    {
        var wireSlot = slot.ToWireValue();
        return _assets
            .Where(a =>
                a.Category == AssetCategory.CharacterSegment &&
                string.Equals(a.Slot, wireSlot, StringComparison.Ordinal) &&
                a.IsCompatibleWith(silhouetteId))
            .ToArray();
    }

    public IReadOnlyList<AssetDefinition> GetAccessories(string silhouetteId, AccessorySlot? slot = null)
    {
        var wireSlot = slot?.ToWireValue();
        return _assets
            .Where(a =>
                a.Category == AssetCategory.CharacterAccessory &&
                a.IsCompatibleWith(silhouetteId) &&
                (wireSlot is null || string.Equals(a.Slot, wireSlot, StringComparison.Ordinal)))
            .ToArray();
    }

    public IReadOnlyList<AppearancePresetDefinition> GetPresets() => _presets;

    public IReadOnlyList<AssetDefinition> SearchAssets(
        AssetCategory? category = null,
        string? slot = null,
        string? silhouetteId = null,
        IReadOnlyCollection<string>? settingTags = null,
        string? query = null,
        Func<string, string>? labelResolver = null)
    {
        IEnumerable<AssetDefinition> results = _assets;

        if (category is not null)
        {
            results = results.Where(a => a.Category == category.Value);
        }

        if (!string.IsNullOrWhiteSpace(slot))
        {
            results = results.Where(a => string.Equals(a.Slot, slot, StringComparison.Ordinal));
        }

        if (!string.IsNullOrWhiteSpace(silhouetteId))
        {
            results = results.Where(a => a.Category == AssetCategory.FaceLayer || a.IsCompatibleWith(silhouetteId));
        }

        // Multiple setting tags operate as UNION (OR), intersected (AND) with category, slot and text query.
        if (settingTags is { Count: > 0 })
        {
            var tagSet = settingTags
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .Select(t => t.Trim())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            if (tagSet.Count > 0)
            {
                results = results.Where(a => a.SettingTags.Any(t => tagSet.Contains(t)));
            }
        }

        if (!string.IsNullOrWhiteSpace(query))
        {
            var needle = query.Trim();
            results = results.Where(a =>
            {
                var label = labelResolver?.Invoke(a.DisplayNameKey) ?? a.DisplayNameKey;
                return label.Contains(needle, StringComparison.OrdinalIgnoreCase) ||
                       a.Id.Contains(needle, StringComparison.OrdinalIgnoreCase) ||
                       a.DisplayNameKey.Contains(needle, StringComparison.OrdinalIgnoreCase) ||
                       a.SettingTags.Any(t => t.Contains(needle, StringComparison.OrdinalIgnoreCase));
            });
        }

        return results.ToArray();
    }

    public AssetDefinition? FindById(string assetId) =>
        !string.IsNullOrWhiteSpace(assetId) && _byId.TryGetValue(assetId, out var def) ? def : null;

    public string? ResolveModelPath(string assetId, string silhouetteId)
    {
        var def = FindById(assetId);
        if (def is null || !def.IsCompatibleWith(silhouetteId))
        {
            return null;
        }

        var relative = def.TryResolveModelPath(silhouetteId);
        var root = ResolvePackRoot(assetId) ?? PackRootDirectory;
        return string.IsNullOrWhiteSpace(relative)
            ? null
            : SafePathValidator.CombineUnderRoot(root, relative);
    }

    public string? ResolveTexturePath(string assetId)
    {
        var def = FindById(assetId);
        if (def is null || string.IsNullOrWhiteSpace(def.TextureRelativePath))
        {
            return null;
        }

        var root = ResolvePackRoot(assetId) ?? PackRootDirectory;
        return SafePathValidator.CombineTextureUnderRoot(root, def.TextureRelativePath);
    }

    public string? ResolvePackRoot(string assetId) =>
        !string.IsNullOrWhiteSpace(assetId) && _packRootByAssetId.TryGetValue(assetId, out var root) ? root : null;

    public IReadOnlyList<AssetDefinition> GetSceneAssets(
        SceneStructuralSlot? slot = null,
        IReadOnlyCollection<string>? settingTags = null,
        string? query = null,
        Func<string, string>? labelResolver = null)
    {
        IEnumerable<AssetDefinition> results = _assets.Where(a =>
            a.Category is AssetCategory.SceneStructure or AssetCategory.SceneProp);

        if (slot is not null)
        {
            var wireSlot = slot.Value.ToWireValue();
            results = results.Where(a => string.Equals(a.Slot, wireSlot, StringComparison.Ordinal));
        }

        if (settingTags is { Count: > 0 })
        {
            var tagSet = settingTags
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .Select(t => t.Trim())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            if (tagSet.Count > 0)
            {
                results = results.Where(a => a.SettingTags.Any(t => tagSet.Contains(t)));
            }
        }

        if (!string.IsNullOrWhiteSpace(query))
        {
            var needle = query.Trim();
            results = results.Where(a =>
            {
                var label = labelResolver?.Invoke(a.DisplayNameKey) ?? a.DisplayNameKey;
                return label.Contains(needle, StringComparison.OrdinalIgnoreCase) ||
                       a.Id.Contains(needle, StringComparison.OrdinalIgnoreCase) ||
                       a.DisplayNameKey.Contains(needle, StringComparison.OrdinalIgnoreCase) ||
                       a.SettingTags.Any(t => t.Contains(needle, StringComparison.OrdinalIgnoreCase));
            });
        }

        return results.ToArray();
    }

    public IReadOnlyList<AssetDefinition> GetCreatures(
        IReadOnlyCollection<string>? settingTags = null,
        string? query = null,
        Func<string, string>? labelResolver = null)
    {
        IEnumerable<AssetDefinition> results = _assets.Where(a => a.Category == AssetCategory.Creature);

        if (settingTags is { Count: > 0 })
        {
            var tagSet = settingTags
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .Select(t => t.Trim())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            if (tagSet.Count > 0)
            {
                results = results.Where(a => a.SettingTags.Any(t => tagSet.Contains(t)));
            }
        }

        if (!string.IsNullOrWhiteSpace(query))
        {
            var needle = query.Trim();
            results = results.Where(a =>
            {
                var label = labelResolver?.Invoke(a.DisplayNameKey) ?? a.DisplayNameKey;
                return label.Contains(needle, StringComparison.OrdinalIgnoreCase) ||
                       a.Id.Contains(needle, StringComparison.OrdinalIgnoreCase) ||
                       a.DisplayNameKey.Contains(needle, StringComparison.OrdinalIgnoreCase) ||
                       a.SettingTags.Any(t => t.Contains(needle, StringComparison.OrdinalIgnoreCase));
            });
        }

        return results.ToArray();
    }

    public string? ResolveThumbnailPath(string assetId)
    {
        var def = FindById(assetId);
        if (def is null || string.IsNullOrWhiteSpace(def.ThumbnailRelativePath))
        {
            return null;
        }

        var root = ResolvePackRoot(assetId) ?? PackRootDirectory;
        return SafePathValidator.CombineTextureUnderRoot(root, def.ThumbnailRelativePath);
    }

    public string? ResolveRelativeModelPath(string assetId, string silhouetteId)
    {
        var def = FindById(assetId);
        if (def is null || !def.IsCompatibleWith(silhouetteId))
        {
            return null;
        }

        var relative = def.TryResolveModelPath(silhouetteId);
        return SafePathValidator.IsSafeRelativeModelPath(relative) ? relative : null;
    }

    private static Result<AssetDefinition> ValidateAsset(RawAsset? item)
    {
        if (item is null ||
            string.IsNullOrWhiteSpace(item.id) || !AssetIdRegex.IsMatch(item.id) ||
            string.IsNullOrWhiteSpace(item.displayNameKey) ||
            string.IsNullOrWhiteSpace(item.license) ||
            string.IsNullOrWhiteSpace(item.author) ||
            !Enum.TryParse<AssetCategory>(item.category, ignoreCase: false, out var category))
        {
            return Result<AssetDefinition>.Failure(ErrorCode.CatalogLoadFailed, "asset_fields");
        }

        if (item.settingTags is null || item.settingTags.Count == 0 ||
            item.settingTags.Any(t => string.IsNullOrWhiteSpace(t) || !TagRegex.IsMatch(t)) ||
            item.settingTags.Distinct(StringComparer.Ordinal).Count() != item.settingTags.Count)
        {
            return Result<AssetDefinition>.Failure(ErrorCode.CatalogLoadFailed, "setting_tags");
        }

        var silhouettes = item.compatibleSilhouettes ?? [];
        if (category is AssetCategory.CharacterSilhouette or AssetCategory.CharacterHead or AssetCategory.CharacterSegment or AssetCategory.CharacterAccessory)
        {
            if (silhouettes.Count == 0 ||
                silhouettes.Any(s => !BodySilhouetteId.IsCanonical(s)) ||
                silhouettes.Distinct(StringComparer.Ordinal).Count() != silhouettes.Count)
            {
                return Result<AssetDefinition>.Failure(ErrorCode.CatalogLoadFailed, "compatible_silhouettes");
            }
        }

        if (category == AssetCategory.FaceLayer && !SlotNames.TryParseFaceLayerCategory(item.slot, out _))
        {
            return Result<AssetDefinition>.Failure(ErrorCode.CatalogLoadFailed, "face_layer_slot");
        }

        if (category == AssetCategory.CharacterSegment && !SlotNames.TryParseModularSlot(item.slot, out _))
        {
            return Result<AssetDefinition>.Failure(ErrorCode.CatalogLoadFailed, "segment_slot");
        }

        if (category == AssetCategory.CharacterAccessory &&
            (!SlotNames.TryParseAccessorySlot(item.slot, out _) ||
             string.IsNullOrWhiteSpace(item.attachBone) ||
             !ValidBones.Contains(item.attachBone)))
        {
            return Result<AssetDefinition>.Failure(ErrorCode.CatalogLoadFailed, "accessory_slot_or_bone");
        }

        if (category is AssetCategory.SceneStructure or AssetCategory.SceneProp or AssetCategory.Creature)
        {
            if (!SceneSlotNames.TryParse(item.slot, out var sceneSlot) ||
                !SceneSlotNames.IsValidForCategory(sceneSlot, category))
            {
                return Result<AssetDefinition>.Failure(ErrorCode.CatalogLoadFailed, "scene_slot");
            }
        }

        var hasDirectPath = !string.IsNullOrWhiteSpace(item.modelRelativePath);
        var hasMap = item.modelPathsBySilhouette is not null && item.modelPathsBySilhouette.Count > 0;
        var hasTexturePath = !string.IsNullOrWhiteSpace(item.textureRelativePath);
        var hasThumbnailPath = !string.IsNullOrWhiteSpace(item.thumbnailRelativePath);
        if (!hasDirectPath && !hasMap && !hasTexturePath)
        {
            return Result<AssetDefinition>.Failure(ErrorCode.CatalogLoadFailed, "model_path_missing");
        }

        if (hasDirectPath && !SafePathValidator.IsSafeRelativeModelPath(item.modelRelativePath))
        {
            return Result<AssetDefinition>.Failure(ErrorCode.CatalogLoadFailed, "unsafe_model_path");
        }

        if (hasTexturePath && !SafePathValidator.IsSafeRelativeTexturePath(item.textureRelativePath))
        {
            return Result<AssetDefinition>.Failure(ErrorCode.CatalogLoadFailed, "unsafe_texture_path");
        }

        if (hasThumbnailPath && !SafePathValidator.IsSafeRelativeTexturePath(item.thumbnailRelativePath))
        {
            return Result<AssetDefinition>.Failure(ErrorCode.CatalogLoadFailed, "unsafe_thumbnail_path");
        }

        if (category == AssetCategory.FaceLayer && !hasTexturePath)
        {
            return Result<AssetDefinition>.Failure(ErrorCode.CatalogLoadFailed, "texture_path_missing");
        }

        AssetFootprint? footprint = null;
        if (item.footprint is not null)
        {
            var fpRes = AssetFootprint.Create(item.footprint.widthX, item.footprint.heightY, item.footprint.depthZ);
            if (!fpRes.IsSuccess)
            {
                return Result<AssetDefinition>.Failure(fpRes.Error!);
            }

            footprint = fpRes.Value;
        }

        var interactivity = SceneInteractivityKind.None;
        if (!string.IsNullOrWhiteSpace(item.interactivity))
        {
            if (!Enum.TryParse(item.interactivity, ignoreCase: false, out interactivity))
            {
                return Result<AssetDefinition>.Failure(ErrorCode.CatalogLoadFailed, "interactivity");
            }
        }

        LightEmissionDefaults? defaultLight = null;
        if (item.defaultLight is not null)
        {
            if (!Enum.TryParse<SceneLightKind>(item.defaultLight.kind, ignoreCase: false, out var lightKind))
            {
                return Result<AssetDefinition>.Failure(ErrorCode.CatalogLoadFailed, "default_light_kind");
            }

            var hexRes = HexColor.Create(item.defaultLight.colorHex);
            if (!hexRes.IsSuccess)
            {
                return Result<AssetDefinition>.Failure(ErrorCode.CatalogLoadFailed, "default_light_color");
            }

            var lightRes = LightEmissionDefaults.Create(
                lightKind,
                hexRes.Value!,
                item.defaultLight.intensity,
                item.defaultLight.rangeMeters,
                item.defaultLight.spotAngleDeg,
                item.defaultLight.castShadow,
                item.defaultLight.isDefaultOn,
                item.defaultLight.offsetY);
            if (!lightRes.IsSuccess)
            {
                return Result<AssetDefinition>.Failure(lightRes.Error!);
            }

            defaultLight = lightRes.Value;
        }

        if (interactivity == SceneInteractivityKind.LightSource && defaultLight is null)
        {
            return Result<AssetDefinition>.Failure(ErrorCode.CatalogLoadFailed, "default_light_missing");
        }

        Dictionary<string, string>? validatedMap = null;
        if (hasMap)
        {
            validatedMap = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var pair in item.modelPathsBySilhouette!)
            {
                if (!BodySilhouetteId.IsCanonical(pair.Key) || !SafePathValidator.IsSafeRelativeModelPath(pair.Value))
                {
                    return Result<AssetDefinition>.Failure(ErrorCode.CatalogLoadFailed, "unsafe_silhouette_model_path");
                }

                validatedMap[pair.Key] = pair.Value;
            }
        }

        return Result<AssetDefinition>.Success(new AssetDefinition(
            item.id,
            item.displayNameKey,
            category,
            item.settingTags.ToArray(),
            item.slot,
            silhouettes.ToArray(),
            item.attachBone,
            item.modelRelativePath,
            validatedMap,
            item.license,
            item.author,
            item.sourceNotes,
            item.hidesHair,
            item.textureRelativePath,
            item.thumbnailRelativePath,
            footprint,
            interactivity,
            defaultLight));
    }

    private static Result<AppearancePresetDefinition> ValidatePreset(RawPreset? raw)
    {
        if (raw is null ||
            string.IsNullOrWhiteSpace(raw.id) || !AssetIdRegex.IsMatch(raw.id) ||
            string.IsNullOrWhiteSpace(raw.displayNameKey) ||
            raw.settingTags is null || raw.settingTags.Count == 0 ||
            raw.settingTags.Any(t => string.IsNullOrWhiteSpace(t) || !TagRegex.IsMatch(t)) ||
            raw.templateAppearance is null ||
            raw.templateAppearance.face is null ||
            raw.templateAppearance.colors is null ||
            raw.templateAppearance.activeAccessoryIds is null)
        {
            return Result<AppearancePresetDefinition>.Failure(ErrorCode.CatalogLoadFailed, "preset_fields");
        }

        var a = raw.templateAppearance;
        var faceRes = FaceConfig.Create(a.face.headId, a.face.eyesId, a.face.eyebrowsId, a.face.mouthId, a.face.detailId);
        if (!faceRes.IsSuccess) return Result<AppearancePresetDefinition>.Failure(ErrorCode.CatalogLoadFailed, "preset_face");

        var colorsRes = CharacterColorPalette.Create(
            a.colors.skinHex,
            a.colors.eyesHex,
            a.colors.hairHex,
            a.colors.upperHex,
            a.colors.lowerHex,
            a.colors.handsHex,
            a.colors.feetHex,
            a.colors.accessoryHex);
        if (!colorsRes.IsSuccess) return Result<AppearancePresetDefinition>.Failure(ErrorCode.CatalogLoadFailed, "preset_colors");

        var appRes = CharacterAppearance.Create(
            a.silhouetteId,
            a.heightScale,
            faceRes.Value!,
            a.upperPartId,
            a.lowerPartId,
            a.handsPartId,
            a.feetPartId,
            a.activeAccessoryIds,
            colorsRes.Value!);
        if (!appRes.IsSuccess) return Result<AppearancePresetDefinition>.Failure(ErrorCode.CatalogLoadFailed, "preset_appearance");

        return Result<AppearancePresetDefinition>.Success(new AppearancePresetDefinition(
            raw.id,
            raw.displayNameKey,
            raw.settingTags.ToArray(),
            appRes.Value!));
    }

    private sealed class RawManifest
    {
        public int schemaVersion { get; set; }
        public string? packId { get; set; }
        public string? packVersion { get; set; }
        public string? displayNameKey { get; set; }
        public string? license { get; set; }
        public string? rigContractVersion { get; set; }
        public List<RawAsset>? assets { get; set; }
        public List<RawPreset>? presets { get; set; }
    }

    private sealed class RawAsset
    {
        public string? id { get; set; }
        public string? displayNameKey { get; set; }
        public string? category { get; set; }
        public List<string>? settingTags { get; set; }
        public string? slot { get; set; }
        public List<string>? compatibleSilhouettes { get; set; }
        public string? attachBone { get; set; }
        public bool hidesHair { get; set; }
        public string? modelRelativePath { get; set; }
        public Dictionary<string, string>? modelPathsBySilhouette { get; set; }
        public string? textureRelativePath { get; set; }
        public string? thumbnailRelativePath { get; set; }
        public RawFootprint? footprint { get; set; }
        public string? interactivity { get; set; }
        public RawDefaultLight? defaultLight { get; set; }
        public string? license { get; set; }
        public string? author { get; set; }
        public string? sourceNotes { get; set; }
    }

    private sealed class RawFootprint
    {
        public float widthX { get; set; }
        public float heightY { get; set; }
        public float depthZ { get; set; }
    }

    private sealed class RawDefaultLight
    {
        public string? kind { get; set; }
        public string? colorHex { get; set; }
        public float intensity { get; set; }
        public float rangeMeters { get; set; }
        public float spotAngleDeg { get; set; }
        public bool castShadow { get; set; }
        public bool isDefaultOn { get; set; }
        public float offsetY { get; set; } = LightEmissionDefaults.DefaultOffsetY;
    }

    private sealed class RawPreset
    {
        public string? id { get; set; }
        public string? displayNameKey { get; set; }
        public List<string>? settingTags { get; set; }
        public RawAppearance? templateAppearance { get; set; }
    }

    private sealed class RawAppearance
    {
        public string? silhouetteId { get; set; }
        public float heightScale { get; set; }
        public RawFace? face { get; set; }
        public string? upperPartId { get; set; }
        public string? lowerPartId { get; set; }
        public string? handsPartId { get; set; }
        public string? feetPartId { get; set; }
        public List<string>? activeAccessoryIds { get; set; }
        public RawColors? colors { get; set; }
    }

    private sealed class RawFace
    {
        public string? headId { get; set; }
        public string? eyesId { get; set; }
        public string? eyebrowsId { get; set; }
        public string? mouthId { get; set; }
        public string? detailId { get; set; }
    }

    private sealed class RawColors
    {
        public string? skinHex { get; set; }
        public string? eyesHex { get; set; }
        public string? hairHex { get; set; }
        public string? upperHex { get; set; }
        public string? lowerHex { get; set; }
        public string? handsHex { get; set; }
        public string? feetHex { get; set; }
        public string? accessoryHex { get; set; }
    }
}
