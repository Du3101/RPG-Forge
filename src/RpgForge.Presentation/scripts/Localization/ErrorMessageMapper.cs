using RpgForge.Domain.Common;

namespace RpgForge.Presentation.Localization;

public static class ErrorMessageMapper
{
    public static string ToTranslationKey(ErrorCode code) => code switch
    {
        ErrorCode.ProjectNameEmpty => "error.project_name_empty",
        ErrorCode.ProjectNameTooLong => "error.project_name_too_long",
        ErrorCode.ProjectNameInvalidChars => "error.project_name_invalid_chars",
        ErrorCode.ProjectDirectoryInvalid => "error.project_directory_invalid",
        ErrorCode.ProjectAlreadyExists => "error.project_already_exists",
        ErrorCode.ProjectNotFound => "error.project_not_found",
        ErrorCode.ProjectFileCorrupted => "error.project_file_corrupted",
        ErrorCode.UnsupportedSchemaVersion => "error.unsupported_schema_version",
        ErrorCode.SaveFailedPermission => "error.save_failed_permission",
        ErrorCode.SaveFailedDiskFull => "error.save_failed_disk_full",
        ErrorCode.SaveFailedIo => "error.save_failed_io",
        ErrorCode.NoOpenProject => "error.no_open_project",
        ErrorCode.AssetNotFound => "error.asset_not_found",
        ErrorCode.IncompatibleAsset => "error.incompatible_asset",
        ErrorCode.CatalogLoadFailed => "error.catalog_load_failed",
        ErrorCode.CharacterNotFound => "error.character_not_found",
        ErrorCode.CharacterFileCorrupted => "error.character_file_corrupted",
        ErrorCode.CharacterNameEmpty => "error.character_name_empty",
        ErrorCode.CharacterNameTooLong => "error.character_name_too_long",
        ErrorCode.InvalidHeightScale => "error.invalid_height_scale",
        ErrorCode.InvalidColorFormat => "error.invalid_color_format",
        ErrorCode.FreeFieldKeyEmpty => "error.free_field_key_empty",
        ErrorCode.FreeFieldLimitExceeded => "error.free_field_limit_exceeded",
        ErrorCode.ImportFileInvalid => "error.import_file_invalid",
        ErrorCode.ExportFailedIo => "error.export_failed_io",
        ErrorCode.SceneNotFound => "error.scene_not_found",
        ErrorCode.SceneFileCorrupted => "error.scene_file_corrupted",
        ErrorCode.SceneNameEmpty => "error.scene_name_empty",
        ErrorCode.SceneNameTooLong => "error.scene_name_too_long",
        ErrorCode.InvalidSceneTransform => "error.invalid_scene_transform",
        ErrorCode.SceneFloorLimitExceeded => "error.scene_floor_limit_exceeded",
        ErrorCode.SceneCannotDeleteLastFloor => "error.scene_cannot_delete_last_floor",
        ErrorCode.SceneFloorNotFound => "error.scene_floor_not_found",
        ErrorCode.InvalidFloorHeight => "error.invalid_floor_height",
        ErrorCode.FloorNameEmpty => "error.floor_name_empty",
        ErrorCode.GroupRequiresAtLeastTwoObjects => "error.group_requires_at_least_two",
        ErrorCode.GroupRequiresSameFloor => "error.group_requires_same_floor",
        ErrorCode.SceneLightLimitExceeded => "error.scene_light_limit_exceeded",
        ErrorCode.SceneShadowLightLimitExceeded => "error.scene_shadow_light_limit_exceeded",
        ErrorCode.ImportExtensionUnsupported => "error.import_extension_unsupported",
        ErrorCode.ImportFileTooLarge => "error.import_file_too_large",
        ErrorCode.ImportTriangleLimitExceeded => "error.import_triangle_limit_exceeded",
        ErrorCode.ImportTextureLimitExceeded => "error.import_texture_limit_exceeded",
        ErrorCode.ImportTextureResolutionExceeded => "error.import_texture_resolution_exceeded",
        ErrorCode.ImportUnsafePathReference => "error.import_unsafe_path_reference",
        ErrorCode.ImportExternalResourceMissing => "error.import_external_resource_missing",
        ErrorCode.ImportModelCorrupted => "error.import_model_corrupted",
        ErrorCode.ImportedAssetNotFound => "error.imported_asset_not_found",
        _ => "error.save_failed_io"
    };

    public static string ToTranslationKey(WarningCode code) => code switch
    {
        WarningCode.RecentProjectsCorrupted => "warning.recent_projects_corrupted",
        WarningCode.MissingAssetFallbackApplied => "warning.missing_asset_fallback",
        WarningCode.ProjectSubfoldersReadOnly => "warning.project_subfolders_readonly",
        WarningCode.ProjectMigratedFromM0 => "warning.project_migrated_m0",
        WarningCode.ProjectMigratedReadOnly => "warning.project_migrated_readonly",
        WarningCode.SomeCharactersCorrupted => "warning.some_characters_corrupted",
        WarningCode.SomeScenesCorrupted => "warning.some_scenes_corrupted",
        WarningCode.MissingSceneAssetFallbackApplied => "warning.missing_scene_asset_fallback",
        WarningCode.ShadowBudgetAutoDisabled => "warning.shadow_budget_auto_disabled",
        WarningCode.CatalogFavoritesCorrupted => "warning.catalog_favorites_corrupted",
        WarningCode.ImportedAssetsIndexCorrupted => "warning.imported_assets_index_corrupted",
        _ => "warning.missing_asset_fallback"
    };
}
