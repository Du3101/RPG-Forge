using RpgForge.Domain.Common;

namespace RpgForge.Domain.Characters;

public sealed record ModularCharacterConfig
{
    public Guid CharacterId { get; }
    public string SilhouetteId { get; }
    public string UpperPartId { get; }
    public string LowerPartId { get; }
    public IReadOnlyList<string> ActiveAccessoryIds { get; }

    public bool Equals(ModularCharacterConfig? other)
    {
        if (ReferenceEquals(this, other)) return true;
        if (other is null) return false;

        return CharacterId == other.CharacterId &&
               string.Equals(SilhouetteId, other.SilhouetteId, StringComparison.Ordinal) &&
               string.Equals(UpperPartId, other.UpperPartId, StringComparison.Ordinal) &&
               string.Equals(LowerPartId, other.LowerPartId, StringComparison.Ordinal) &&
               ActiveAccessoryIds.SequenceEqual(other.ActiveAccessoryIds, StringComparer.Ordinal);
    }

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(CharacterId);
        hash.Add(SilhouetteId, StringComparer.Ordinal);
        hash.Add(UpperPartId, StringComparer.Ordinal);
        hash.Add(LowerPartId, StringComparer.Ordinal);
        foreach (var id in ActiveAccessoryIds)
        {
            hash.Add(id, StringComparer.Ordinal);
        }

        return hash.ToHashCode();
    }

    private ModularCharacterConfig(
        Guid characterId,
        string silhouetteId,
        string upperPartId,
        string lowerPartId,
        IReadOnlyList<string> activeAccessoryIds)
    {
        CharacterId = characterId;
        SilhouetteId = silhouetteId;
        UpperPartId = upperPartId;
        LowerPartId = lowerPartId;
        ActiveAccessoryIds = activeAccessoryIds;
    }

    public static Result<ModularCharacterConfig> Create(
        Guid characterId,
        string silhouetteId,
        string upperPartId,
        string lowerPartId,
        IEnumerable<string>? activeAccessoryIds = null)
    {
        if (characterId == Guid.Empty)
        {
            return Result<ModularCharacterConfig>.Failure(ErrorCode.ProjectFileCorrupted, "characterId");
        }

        if (string.IsNullOrWhiteSpace(silhouetteId) ||
            string.IsNullOrWhiteSpace(upperPartId) ||
            string.IsNullOrWhiteSpace(lowerPartId))
        {
            return Result<ModularCharacterConfig>.Failure(ErrorCode.AssetNotFound);
        }

        var normalizedAccessories = NormalizeAccessories(activeAccessoryIds);
        return Result<ModularCharacterConfig>.Success(
            new ModularCharacterConfig(
                characterId,
                silhouetteId.Trim(),
                upperPartId.Trim(),
                lowerPartId.Trim(),
                normalizedAccessories));
    }

    public ModularCharacterConfig WithSilhouette(string silhouetteId) =>
        new(CharacterId, silhouetteId.Trim(), UpperPartId, LowerPartId, ActiveAccessoryIds);

    public ModularCharacterConfig WithGarment(ModularSlot slot, string assetId) => slot switch
    {
        ModularSlot.Upper => new(CharacterId, SilhouetteId, assetId.Trim(), LowerPartId, ActiveAccessoryIds),
        ModularSlot.Lower => new(CharacterId, SilhouetteId, UpperPartId, assetId.Trim(), ActiveAccessoryIds),
        _ => throw new ArgumentOutOfRangeException(nameof(slot), slot, null)
    };

    public ModularCharacterConfig WithAccessories(IEnumerable<string> activeAccessoryIds) =>
        new(CharacterId, SilhouetteId, UpperPartId, LowerPartId, NormalizeAccessories(activeAccessoryIds));

    public bool HasAccessory(string assetId) =>
        ActiveAccessoryIds.Any(id => string.Equals(id, assetId, StringComparison.Ordinal));

    private static IReadOnlyList<string> NormalizeAccessories(IEnumerable<string>? accessories)
    {
        if (accessories is null)
        {
            return Array.Empty<string>();
        }

        return accessories
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id.Trim())
            .Distinct(StringComparer.Ordinal)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray();
    }
}
