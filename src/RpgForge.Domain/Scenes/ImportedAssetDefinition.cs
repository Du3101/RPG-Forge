using System.Text.RegularExpressions;
using RpgForge.Domain.Assets;
using RpgForge.Domain.Common;

namespace RpgForge.Domain.Scenes;

public enum ImportedAssetClassification
{
    SceneStaticObject,
    ReadyCreature
}

public enum ImportedAssetFinishMode
{
    KeepOriginal,
    ApplyPsxModernized
}

public sealed record ImportedAssetDefinition
{
    public const int MaxNameLength = 80;
    public const float MinInitialScale = 0.1f;
    public const float MaxInitialScale = 10.0f;
    public const int MaxTriangles = 50_000;
    public const int MaxTextures = 16;
    public const long MaxFileSizeBytes = 26_214_400L;
    public const int MaxModelRelativePathLength = 240;

    private static readonly Regex TagRegex = new(@"^[a-z0-9_-]+$", RegexOptions.Compiled);

    public Guid Id { get; }
    public string Name { get; }
    public ImportedAssetClassification Classification { get; }
    public SceneStructuralSlot Slot { get; }
    public IReadOnlyList<string> SettingTags { get; }
    public string ModelRelativePath { get; }
    public float InitialScale { get; }
    public bool AlignPivotToGround { get; }
    public ImportedAssetFinishMode FinishMode { get; }
    public int TriangleCount { get; }
    public int TextureCount { get; }
    public long FileSizeBytes { get; }
    public string SourceFormat { get; }
    public DateTimeOffset ImportedAtUtc { get; }

    private ImportedAssetDefinition(
        Guid id,
        string name,
        ImportedAssetClassification classification,
        SceneStructuralSlot slot,
        IReadOnlyList<string> settingTags,
        string modelRelativePath,
        float initialScale,
        bool alignPivotToGround,
        ImportedAssetFinishMode finishMode,
        int triangleCount,
        int textureCount,
        long fileSizeBytes,
        string sourceFormat,
        DateTimeOffset importedAtUtc)
    {
        Id = id;
        Name = name;
        Classification = classification;
        Slot = slot;
        SettingTags = settingTags;
        ModelRelativePath = modelRelativePath;
        InitialScale = initialScale;
        AlignPivotToGround = alignPivotToGround;
        FinishMode = finishMode;
        TriangleCount = triangleCount;
        TextureCount = textureCount;
        FileSizeBytes = fileSizeBytes;
        SourceFormat = sourceFormat;
        ImportedAtUtc = importedAtUtc;
    }

    public static bool IsSlotCompatibleWith(ImportedAssetClassification classification, SceneStructuralSlot slot) =>
        classification == ImportedAssetClassification.ReadyCreature
            ? slot == SceneStructuralSlot.Creature
            : slot != SceneStructuralSlot.Creature;

    public static Result<ImportedAssetDefinition> Create(
        Guid id,
        string? name,
        ImportedAssetClassification classification,
        SceneStructuralSlot slot,
        IReadOnlyList<string>? settingTags,
        string? modelRelativePath,
        float initialScale,
        bool alignPivotToGround,
        ImportedAssetFinishMode finishMode,
        int triangleCount,
        int textureCount,
        long fileSizeBytes,
        string? sourceFormat,
        DateTimeOffset importedAtUtc)
    {
        if (id == Guid.Empty || !Enum.IsDefined(classification) || !Enum.IsDefined(slot) || !Enum.IsDefined(finishMode))
        {
            return Result<ImportedAssetDefinition>.Failure(ErrorCode.ImportModelCorrupted, "metadata");
        }

        if (!IsSlotCompatibleWith(classification, slot))
        {
            return Result<ImportedAssetDefinition>.Failure(ErrorCode.IncompatibleAsset, "slot");
        }

        var trimmedName = (name ?? string.Empty).Trim();
        if (trimmedName.Length == 0 || trimmedName.Length > MaxNameLength)
        {
            return Result<ImportedAssetDefinition>.Failure(ErrorCode.ImportFileInvalid, "name");
        }

        var cleanTags = (settingTags ?? Array.Empty<string>())
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Select(t => t.Trim().ToLowerInvariant())
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (cleanTags.Length == 0 || cleanTags.Any(t => !TagRegex.IsMatch(t)))
        {
            return Result<ImportedAssetDefinition>.Failure(ErrorCode.ImportFileInvalid, "settingTags");
        }

        var cleanPath = (modelRelativePath ?? string.Empty).Trim().Replace('\\', '/');
        if (cleanPath.Length < 5 || cleanPath.Length > MaxModelRelativePathLength)
        {
            return Result<ImportedAssetDefinition>.Failure(ErrorCode.ImportUnsafePathReference, "modelRelativePath");
        }

        if (!float.IsFinite(initialScale) || initialScale < MinInitialScale || initialScale > MaxInitialScale)
        {
            return Result<ImportedAssetDefinition>.Failure(ErrorCode.InvalidSceneTransform, "initialScale");
        }

        if (triangleCount < 0 || triangleCount > MaxTriangles)
        {
            return Result<ImportedAssetDefinition>.Failure(ErrorCode.ImportTriangleLimitExceeded);
        }

        if (textureCount < 0 || textureCount > MaxTextures)
        {
            return Result<ImportedAssetDefinition>.Failure(ErrorCode.ImportTextureLimitExceeded);
        }

        if (fileSizeBytes < 1 || fileSizeBytes > MaxFileSizeBytes)
        {
            return Result<ImportedAssetDefinition>.Failure(ErrorCode.ImportFileTooLarge);
        }

        var cleanFormat = (sourceFormat ?? string.Empty).Trim().ToLowerInvariant();
        if (cleanFormat is not ("glb" or "gltf"))
        {
            return Result<ImportedAssetDefinition>.Failure(ErrorCode.ImportExtensionUnsupported);
        }

        return Result<ImportedAssetDefinition>.Success(new ImportedAssetDefinition(
            id,
            trimmedName,
            classification,
            slot,
            cleanTags,
            cleanPath,
            initialScale,
            alignPivotToGround,
            finishMode,
            triangleCount,
            textureCount,
            fileSizeBytes,
            cleanFormat,
            importedAtUtc.ToUniversalTime()));
    }

    public Result<ImportedAssetDefinition> WithUpdatedMetadata(
        string? name,
        SceneStructuralSlot slot,
        IReadOnlyList<string>? settingTags,
        float initialScale,
        bool alignPivotToGround,
        ImportedAssetFinishMode finishMode)
    {
        // Classification is deliberately immutable after import to protect saved scenes.
        return Create(
            Id,
            name,
            Classification,
            slot,
            settingTags,
            ModelRelativePath,
            initialScale,
            alignPivotToGround,
            finishMode,
            TriangleCount,
            TextureCount,
            FileSizeBytes,
            SourceFormat,
            ImportedAtUtc);
    }
}

public sealed record ProjectImportsIndexDocument
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; }
    public IReadOnlyList<ImportedAssetDefinition> Items { get; }

    public ProjectImportsIndexDocument(int schemaVersion, IReadOnlyList<ImportedAssetDefinition> items)
    {
        SchemaVersion = schemaVersion;
        Items = items;
    }

    public static ProjectImportsIndexDocument Empty =>
        new(CurrentSchemaVersion, Array.Empty<ImportedAssetDefinition>());
}
