namespace RpgForge.Domain.Common;

public enum ErrorCode
{
    ProjectNameEmpty,
    ProjectNameTooLong,
    ProjectNameInvalidChars,
    ProjectDirectoryInvalid,
    ProjectAlreadyExists,
    ProjectNotFound,
    ProjectFileCorrupted,
    UnsupportedSchemaVersion,
    SaveFailedPermission,
    SaveFailedDiskFull,
    SaveFailedIo,
    NoOpenProject,
    AssetNotFound,
    IncompatibleAsset,
    CatalogLoadFailed,
    CharacterNotFound,
    CharacterFileCorrupted,
    CharacterNameEmpty,
    CharacterNameTooLong,
    InvalidHeightScale,
    InvalidColorFormat,
    FreeFieldKeyEmpty,
    FreeFieldLimitExceeded,
    ImportFileInvalid,
    ExportFailedIo,
    SceneNotFound,
    SceneFileCorrupted,
    SceneNameEmpty,
    SceneNameTooLong,
    InvalidSceneTransform,
    SceneFloorLimitExceeded,
    SceneCannotDeleteLastFloor,
    SceneFloorNotFound,
    InvalidFloorHeight,
    FloorNameEmpty,
    GroupRequiresAtLeastTwoObjects,
    GroupRequiresSameFloor,
    SceneLightLimitExceeded,
    SceneShadowLightLimitExceeded,
    ImportExtensionUnsupported,
    ImportFileTooLarge,
    ImportTriangleLimitExceeded,
    ImportTextureLimitExceeded,
    ImportTextureResolutionExceeded,
    ImportUnsafePathReference,
    ImportExternalResourceMissing,
    ImportModelCorrupted,
    ImportedAssetNotFound
}

public enum WarningCode
{
    RecentProjectsCorrupted,
    MissingAssetFallbackApplied,
    ProjectSubfoldersReadOnly,
    ProjectMigratedFromM0,
    ProjectMigratedReadOnly,
    SomeCharactersCorrupted,
    SomeScenesCorrupted,
    MissingSceneAssetFallbackApplied,
    ShadowBudgetAutoDisabled,
    CatalogFavoritesCorrupted,
    ImportedAssetsIndexCorrupted
}

public sealed record AppError(
    ErrorCode Code,
    string? ContextKey = null,
    IReadOnlyDictionary<string, string>? Params = null);

public sealed record AppWarning(
    WarningCode Code,
    IReadOnlyDictionary<string, string>? Params = null);
