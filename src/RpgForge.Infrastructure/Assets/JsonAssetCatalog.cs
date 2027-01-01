using System.Text.Json;
using System.Text.RegularExpressions;
using RpgForge.Application.Abstractions;
using RpgForge.Domain.Assets;
using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;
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
    private readonly List<AssetDefinition> _assets;

    public AssetPackManifest Manifest { get; }
    public string PackRootDirectory { get; }

    private JsonAssetCatalog(AssetPackManifest manifest, string packRootDirectory)
    {
        Manifest = manifest;
        PackRootDirectory = Path.GetFullPath(packRootDirectory);
        _assets = manifest.Assets.ToList();
        _byId = _assets.ToDictionary(a => a.Id, StringComparer.Ordinal);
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
        }

        var manifest = new AssetPackManifest(
            raw.schemaVersion,
            raw.packId,
            raw.packVersion,
            raw.displayNameKey,
            raw.license,
            raw.rigContractVersion,
            definitions);

        return Result<JsonAssetCatalog>.Success(new JsonAssetCatalog(manifest, packRootDirectory));
    }

    public IReadOnlyList<AssetDefinition> GetSilhouettes() =>
        _assets.Where(a => a.Category == AssetCategory.CharacterSilhouette).ToArray();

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

    public IReadOnlyList<AssetDefinition> GetAccessories(string silhouetteId) =>
        _assets
            .Where(a =>
                a.Category == AssetCategory.CharacterAccessory &&
                a.IsCompatibleWith(silhouetteId))
            .ToArray();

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
        return string.IsNullOrWhiteSpace(relative)
            ? null
            : SafePathValidator.CombineUnderRoot(PackRootDirectory, relative);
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
        if (category is AssetCategory.CharacterSilhouette or AssetCategory.CharacterSegment or AssetCategory.CharacterAccessory)
        {
            if (silhouettes.Count == 0 ||
                silhouettes.Any(s => !BodySilhouetteId.IsCanonical(s)) ||
                silhouettes.Distinct(StringComparer.Ordinal).Count() != silhouettes.Count)
            {
                return Result<AssetDefinition>.Failure(ErrorCode.CatalogLoadFailed, "compatible_silhouettes");
            }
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

        var hasDirectPath = !string.IsNullOrWhiteSpace(item.modelRelativePath);
        var hasMap = item.modelPathsBySilhouette is not null && item.modelPathsBySilhouette.Count > 0;
        if (!hasDirectPath && !hasMap)
        {
            return Result<AssetDefinition>.Failure(ErrorCode.CatalogLoadFailed, "model_path_missing");
        }

        if (hasDirectPath && !SafePathValidator.IsSafeRelativeModelPath(item.modelRelativePath))
        {
            return Result<AssetDefinition>.Failure(ErrorCode.CatalogLoadFailed, "unsafe_model_path");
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
            item.sourceNotes));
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
        public string? modelRelativePath { get; set; }
        public Dictionary<string, string>? modelPathsBySilhouette { get; set; }
        public string? license { get; set; }
        public string? author { get; set; }
        public string? sourceNotes { get; set; }
    }
}
