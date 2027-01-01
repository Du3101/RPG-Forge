namespace RpgForge.Domain.Scenes;

public sealed record CatalogFavoritesDocument
{
    public const int CurrentSchemaVersion = 1;
    public const int MaxAssetIdLength = 120;

    public int SchemaVersion { get; }
    public IReadOnlyList<string> FavoriteAssetIds { get; }

    public CatalogFavoritesDocument(int schemaVersion, IReadOnlyCollection<string> favoriteAssetIds)
    {
        SchemaVersion = schemaVersion;
        FavoriteAssetIds = favoriteAssetIds
            .Where(id => !string.IsNullOrWhiteSpace(id) && id.Length <= MaxAssetIdLength)
            .Select(id => id.Trim())
            .Distinct(StringComparer.Ordinal)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray();
    }

    public static CatalogFavoritesDocument Empty => new(CurrentSchemaVersion, Array.Empty<string>());

    public CatalogFavoritesDocument Toggle(string assetId)
    {
        var trimmed = assetId.Trim();
        var set = new HashSet<string>(FavoriteAssetIds, StringComparer.Ordinal);
        if (!set.Add(trimmed))
        {
            set.Remove(trimmed);
        }

        return new CatalogFavoritesDocument(CurrentSchemaVersion, set);
    }
}
