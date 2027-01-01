using System.Text.Json;
using RpgForge.Application.Abstractions;
using RpgForge.Domain.Assets;
using RpgForge.Domain.Common;
using RpgForge.Domain.Scenes;

namespace RpgForge.Infrastructure.Persistence;

public sealed class JsonProjectImportRepository : IProjectImportRepository
{
    private const string ImportsFolderName = "imports";
    private const string ModelsFolderName = "models";
    private const string IndexFileName = "index.json";

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        AllowTrailingCommas = false
    };

    public Task<Result<ImportListResult>> ListAsync(string projectDirectory, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var indexPath = GetIndexPath(projectDirectory);
        if (!File.Exists(indexPath))
        {
            return Task.FromResult(Result<ImportListResult>.Success(new ImportListResult([], [])));
        }

        try
        {
            var json = File.ReadAllText(indexPath, AtomicFileWriter.Utf8NoBom);
            var dto = JsonSerializer.Deserialize<IndexDto>(json, SerializerOptions);
            if (dto is null || dto.SchemaVersion != ProjectImportsIndexDocument.CurrentSchemaVersion || dto.Items is null)
            {
                BackupCorruptedIndex(indexPath);
                return Task.FromResult(Result<ImportListResult>.Success(new ImportListResult(
                    [],
                    [new AppWarning(WarningCode.ImportedAssetsIndexCorrupted)])));
            }

            var items = new List<ImportedAssetDefinition>();
            var hadBadItem = false;
            foreach (var raw in dto.Items)
            {
                if (raw is null ||
                    !Enum.TryParse<ImportedAssetClassification>(raw.Classification, out var classification) ||
                    !SceneSlotNames.TryParse(raw.Slot, out var slot) ||
                    !Enum.TryParse<ImportedAssetFinishMode>(raw.FinishMode, out var finishMode))
                {
                    hadBadItem = true;
                    continue;
                }

                var created = ImportedAssetDefinition.Create(
                    raw.Id,
                    raw.Name,
                    classification,
                    slot,
                    raw.SettingTags,
                    raw.ModelRelativePath,
                    raw.InitialScale,
                    raw.AlignPivotToGround,
                    finishMode,
                    raw.TriangleCount,
                    raw.TextureCount,
                    raw.FileSizeBytes,
                    raw.SourceFormat,
                    raw.ImportedAtUtc);

                if (created.IsSuccess)
                {
                    items.Add(created.Value!);
                }
                else
                {
                    hadBadItem = true;
                }
            }

            IReadOnlyList<AppWarning> warnings = hadBadItem
                ? [new AppWarning(WarningCode.ImportedAssetsIndexCorrupted)]
                : [];
            return Task.FromResult(Result<ImportListResult>.Success(new ImportListResult(items, warnings)));
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            BackupCorruptedIndex(indexPath);
            return Task.FromResult(Result<ImportListResult>.Success(new ImportListResult(
                [],
                [new AppWarning(WarningCode.ImportedAssetsIndexCorrupted)])));
        }
    }

    public Task<Result> SaveIndexAsync(string projectDirectory, ProjectImportsIndexDocument index, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var indexPath = GetIndexPath(projectDirectory);
        var dto = new IndexDto
        {
            SchemaVersion = index.SchemaVersion,
            Items = index.Items.Select(i => new ItemDto
            {
                Id = i.Id,
                Name = i.Name,
                Classification = i.Classification.ToString(),
                Slot = i.Slot.ToWireValue(),
                SettingTags = i.SettingTags.ToList(),
                ModelRelativePath = i.ModelRelativePath,
                InitialScale = i.InitialScale,
                AlignPivotToGround = i.AlignPivotToGround,
                FinishMode = i.FinishMode.ToString(),
                TriangleCount = i.TriangleCount,
                TextureCount = i.TextureCount,
                FileSizeBytes = i.FileSizeBytes,
                SourceFormat = i.SourceFormat,
                ImportedAtUtc = i.ImportedAtUtc
            }).ToList()
        };

        var json = JsonSerializer.Serialize(dto, SerializerOptions);
        return Task.FromResult(AtomicFileWriter.WriteTextAtomically(indexPath, json, createBackup: true));
    }

    public Task<Result<ImportedAssetDefinition>> CopyValidatedModelAsync(
        string projectDirectory,
        GltfValidationReport report,
        ImportedAssetDefinition metadata,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var modelsRoot = Path.Combine(projectDirectory, ImportsFolderName, ModelsFolderName);
        var tempDir = Path.Combine(modelsRoot, $".tmp-{metadata.Id:D}");
        var finalDir = Path.Combine(modelsRoot, metadata.Id.ToString("D"));

        try
        {
            Directory.CreateDirectory(modelsRoot);
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
            Directory.CreateDirectory(tempDir);

            var mainFileName = SanitizeFileName(Path.GetFileName(report.SourceFilePath), report.SourceFormat);
            var sourceDir = Path.GetDirectoryName(Path.GetFullPath(report.SourceFilePath)) ?? string.Empty;
            var mainDest = Path.Combine(tempDir, mainFileName);
            File.Copy(report.SourceFilePath, mainDest, overwrite: true);

            foreach (var relResource in report.ExternalRelativeResources)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var srcRes = SafePathValidator.CombineAllowedResourceUnderRoot(sourceDir, relResource);
                var dstRes = SafePathValidator.CombineAllowedResourceUnderRoot(tempDir, relResource);
                if (string.IsNullOrWhiteSpace(srcRes) || string.IsNullOrWhiteSpace(dstRes))
                {
                    CleanupTempDir(tempDir);
                    return Task.FromResult(Result<ImportedAssetDefinition>.Failure(ErrorCode.ImportUnsafePathReference));
                }

                if (!File.Exists(srcRes))
                {
                    CleanupTempDir(tempDir);
                    return Task.FromResult(Result<ImportedAssetDefinition>.Failure(ErrorCode.ImportExternalResourceMissing));
                }

                var dstFolder = Path.GetDirectoryName(dstRes);
                if (!string.IsNullOrWhiteSpace(dstFolder))
                {
                    Directory.CreateDirectory(dstFolder);
                }

                File.Copy(srcRes, dstRes, overwrite: true);
            }

            if (Directory.Exists(finalDir))
            {
                Directory.Delete(finalDir, recursive: true);
            }

            Directory.Move(tempDir, finalDir);

            var relModelPath = $"models/{metadata.Id:D}/{mainFileName}";
            var updated = ImportedAssetDefinition.Create(
                metadata.Id,
                metadata.Name,
                metadata.Classification,
                metadata.Slot,
                metadata.SettingTags,
                relModelPath,
                metadata.InitialScale,
                metadata.AlignPivotToGround,
                metadata.FinishMode,
                report.TriangleCount,
                report.TextureCount,
                report.TotalFileSizeBytes,
                report.SourceFormat,
                metadata.ImportedAtUtc);

            return Task.FromResult(updated);
        }
        catch (UnauthorizedAccessException)
        {
            CleanupTempDir(tempDir);
            return Task.FromResult(Result<ImportedAssetDefinition>.Failure(ErrorCode.SaveFailedPermission));
        }
        catch (IOException)
        {
            CleanupTempDir(tempDir);
            return Task.FromResult(Result<ImportedAssetDefinition>.Failure(ErrorCode.SaveFailedIo));
        }
        catch (Exception)
        {
            CleanupTempDir(tempDir);
            return Task.FromResult(Result<ImportedAssetDefinition>.Failure(ErrorCode.SaveFailedIo));
        }
    }

    public Task<Result> DeleteModelFilesAsync(string projectDirectory, ImportedAssetDefinition item, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var modelDir = Path.Combine(projectDirectory, ImportsFolderName, ModelsFolderName, item.Id.ToString("D"));
        try
        {
            if (Directory.Exists(modelDir))
            {
                Directory.Delete(modelDir, recursive: true);
            }

            return Task.FromResult(Result.Success());
        }
        catch (UnauthorizedAccessException)
        {
            return Task.FromResult(Result.Failure(ErrorCode.SaveFailedPermission));
        }
        catch (IOException)
        {
            return Task.FromResult(Result.Failure(ErrorCode.SaveFailedIo));
        }
    }

    public string? ResolveModelDiskPath(string projectDirectory, ImportedAssetDefinition item)
    {
        if (string.IsNullOrWhiteSpace(projectDirectory)) return null;
        var importsRoot = Path.Combine(projectDirectory, ImportsFolderName);
        return SafePathValidator.CombineUnderRoot(importsRoot, item.ModelRelativePath);
    }

    private static string GetIndexPath(string projectDirectory) =>
        Path.Combine(projectDirectory, ImportsFolderName, IndexFileName);

    private static string SanitizeFileName(string rawName, string format)
    {
        var invalid = Path.GetInvalidFileNameChars().ToHashSet();
        var stem = Path.GetFileNameWithoutExtension(rawName);
        var clean = new string(stem.Select(c => invalid.Contains(c) || c == ' ' ? '_' : c).ToArray()).Trim('_', '.');
        if (string.IsNullOrWhiteSpace(clean)) clean = "model";
        if (clean.Length > 64) clean = clean[..64];
        return $"{clean}.{format}";
    }

    private static void CleanupTempDir(string tempDir)
    {
        try
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
        catch
        {
            // Swallow cleanup errors during rollback.
        }
    }

    private static void BackupCorruptedIndex(string indexPath)
    {
        try
        {
            var stamp = DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmssfff");
            File.Move(indexPath, $"{indexPath}.corrupt-{stamp}", overwrite: true);
        }
        catch
        {
            // Continue safely with empty index list.
        }
    }

    private sealed class IndexDto
    {
        public int SchemaVersion { get; set; }
        public List<ItemDto>? Items { get; set; }
    }

    private sealed class ItemDto
    {
        public Guid Id { get; set; }
        public string? Name { get; set; }
        public string? Classification { get; set; }
        public string? Slot { get; set; }
        public List<string>? SettingTags { get; set; }
        public string? ModelRelativePath { get; set; }
        public float InitialScale { get; set; }
        public bool AlignPivotToGround { get; set; }
        public string? FinishMode { get; set; }
        public int TriangleCount { get; set; }
        public int TextureCount { get; set; }
        public long FileSizeBytes { get; set; }
        public string? SourceFormat { get; set; }
        public DateTimeOffset ImportedAtUtc { get; set; }
    }
}
