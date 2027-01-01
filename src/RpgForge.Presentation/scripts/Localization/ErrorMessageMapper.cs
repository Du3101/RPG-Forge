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
        _ => "warning.missing_asset_fallback"
    };
}
