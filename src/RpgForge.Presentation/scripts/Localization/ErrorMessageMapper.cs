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
        _ => "error.save_failed_io"
    };

    public static string ToTranslationKey(WarningCode code) => code switch
    {
        WarningCode.RecentProjectsCorrupted => "warning.recent_projects_corrupted",
        WarningCode.MissingAssetFallbackApplied => "warning.missing_asset_fallback",
        WarningCode.ProjectSubfoldersReadOnly => "warning.project_subfolders_readonly",
        _ => "warning.missing_asset_fallback"
    };
}
