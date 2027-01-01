namespace RpgForge.Domain.Assets;

public sealed record AssetPackManifest(
    int SchemaVersion,
    string PackId,
    string PackVersion,
    string DisplayNameKey,
    string License,
    string? RigContractVersion,
    IReadOnlyList<AssetDefinition> Assets)
{
    public const int CurrentSchemaVersion = 1;
}

public sealed record AssetDefinition(
    string Id,
    string DisplayNameKey,
    AssetCategory Category,
    IReadOnlyList<string> SettingTags,
    string? Slot,
    IReadOnlyList<string> CompatibleSilhouettes,
    string? AttachBone,
    string? ModelRelativePath,
    IReadOnlyDictionary<string, string>? ModelPathsBySilhouette,
    string License,
    string Author,
    string? SourceNotes = null)
{
    public bool IsCompatibleWith(string silhouetteId) =>
        CompatibleSilhouettes.Any(s => string.Equals(s, silhouetteId, StringComparison.Ordinal));

    public string? TryResolveModelPath(string silhouetteId)
    {
        if (ModelPathsBySilhouette is not null &&
            ModelPathsBySilhouette.TryGetValue(silhouetteId, out var silhouettePath) &&
            !string.IsNullOrWhiteSpace(silhouettePath))
        {
            return silhouettePath;
        }

        return string.IsNullOrWhiteSpace(ModelRelativePath) ? null : ModelRelativePath;
    }
}
