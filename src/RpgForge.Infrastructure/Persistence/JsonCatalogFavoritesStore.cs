using System.Text.Json;
using RpgForge.Application.Abstractions;
using RpgForge.Domain.Common;
using RpgForge.Domain.Scenes;

namespace RpgForge.Infrastructure.Persistence;

public sealed class JsonCatalogFavoritesStore : ICatalogFavoritesStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        AllowTrailingCommas = false
    };

    private readonly string _filePath;

    public JsonCatalogFavoritesStore(string? customFilePath = null)
    {
        if (!string.IsNullOrWhiteSpace(customFilePath))
        {
            _filePath = Path.GetFullPath(customFilePath);
            return;
        }

        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        _filePath = Path.Combine(localAppData, "RpgForge", "catalog-favorites.json");
    }

    public Task<LoadFavoritesResult> GetAllAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!File.Exists(_filePath))
        {
            return Task.FromResult(new LoadFavoritesResult(new HashSet<string>(StringComparer.Ordinal)));
        }

        try
        {
            var json = File.ReadAllText(_filePath, AtomicFileWriter.Utf8NoBom);
            var dto = JsonSerializer.Deserialize<FavoritesDto>(json, SerializerOptions);
            if (dto is null ||
                dto.SchemaVersion != CatalogFavoritesDocument.CurrentSchemaVersion ||
                dto.FavoriteAssetIds is null)
            {
                BackupCorruptedFile();
                return Task.FromResult(new LoadFavoritesResult(
                    new HashSet<string>(StringComparer.Ordinal),
                    new AppWarning(WarningCode.CatalogFavoritesCorrupted)));
            }

            var doc = new CatalogFavoritesDocument(dto.SchemaVersion, dto.FavoriteAssetIds);
            return Task.FromResult(new LoadFavoritesResult(new HashSet<string>(doc.FavoriteAssetIds, StringComparer.Ordinal)));
        }
        catch (JsonException)
        {
            BackupCorruptedFile();
            return Task.FromResult(new LoadFavoritesResult(
                new HashSet<string>(StringComparer.Ordinal),
                new AppWarning(WarningCode.CatalogFavoritesCorrupted)));
        }
        catch (IOException)
        {
            BackupCorruptedFile();
            return Task.FromResult(new LoadFavoritesResult(
                new HashSet<string>(StringComparer.Ordinal),
                new AppWarning(WarningCode.CatalogFavoritesCorrupted)));
        }
    }

    public async Task<Result<IReadOnlySet<string>>> ToggleAsync(string assetId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var trimmed = (assetId ?? string.Empty).Trim();
        // Favorites are strictly restricted to internal catalog string IDs (never empty or bare import GUIDs).
        if (trimmed.Length == 0 ||
            trimmed.Length > CatalogFavoritesDocument.MaxAssetIdLength ||
            Guid.TryParse(trimmed, out _))
        {
            return Result<IReadOnlySet<string>>.Failure(ErrorCode.AssetNotFound, "favorite_asset_id");
        }

        var loaded = await GetAllAsync(cancellationToken);
        var doc = new CatalogFavoritesDocument(CatalogFavoritesDocument.CurrentSchemaVersion, loaded.FavoriteAssetIds)
            .Toggle(trimmed);

        var dto = new FavoritesDto
        {
            SchemaVersion = doc.SchemaVersion,
            FavoriteAssetIds = doc.FavoriteAssetIds.ToList()
        };

        var json = JsonSerializer.Serialize(dto, SerializerOptions);
        var saveRes = AtomicFileWriter.WriteTextAtomically(_filePath, json, createBackup: true);
        if (!saveRes.IsSuccess)
        {
            return Result<IReadOnlySet<string>>.Failure(saveRes.Error!);
        }

        return Result<IReadOnlySet<string>>.Success(new HashSet<string>(doc.FavoriteAssetIds, StringComparer.Ordinal));
    }

    private void BackupCorruptedFile()
    {
        try
        {
            var stamp = DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmssfff");
            var backupPath = $"{_filePath}.corrupt-{stamp}";
            File.Move(_filePath, backupPath, overwrite: true);
        }
        catch
        {
            // Keep running safely with empty favorites list even if backup rename fails.
        }
    }

    private sealed class FavoritesDto
    {
        public int SchemaVersion { get; set; }
        public List<string>? FavoriteAssetIds { get; set; }
    }
}
