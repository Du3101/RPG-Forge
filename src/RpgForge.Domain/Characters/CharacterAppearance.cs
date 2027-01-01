using RpgForge.Domain.Common;

namespace RpgForge.Domain.Characters;

public sealed record CharacterAppearance
{
    public const float MinHeightScale = 0.85f;
    public const float MaxHeightScale = 1.15f;
    public const float DefaultHeightScale = 1.00f;
    public const int MaxAccessories = 5;

    public const string DefaultUpperPartId = "core.m0.upper.jacket";
    public const string DefaultLowerPartId = "core.m0.lower.jeans";
    public const string DefaultHandsPartId = "core.m1.hands.bare";
    public const string DefaultFeetPartId = "core.m1.feet.boots_urban";

    public string SilhouetteId { get; }
    public float HeightScale { get; }
    public FaceConfig Face { get; }
    public string UpperPartId { get; }
    public string LowerPartId { get; }
    public string HandsPartId { get; }
    public string FeetPartId { get; }
    public IReadOnlyList<string> ActiveAccessoryIds { get; }
    public CharacterColorPalette Colors { get; }

    public static CharacterAppearance Default { get; } = new(
        BodySilhouetteId.BodyA,
        DefaultHeightScale,
        FaceConfig.Default,
        DefaultUpperPartId,
        DefaultLowerPartId,
        DefaultHandsPartId,
        DefaultFeetPartId,
        Array.Empty<string>(),
        CharacterColorPalette.Default);

    public bool Equals(CharacterAppearance? other)
    {
        if (ReferenceEquals(this, other)) return true;
        if (other is null) return false;

        return string.Equals(SilhouetteId, other.SilhouetteId, StringComparison.Ordinal) &&
               HeightScale.Equals(other.HeightScale) &&
               Face == other.Face &&
               string.Equals(UpperPartId, other.UpperPartId, StringComparison.Ordinal) &&
               string.Equals(LowerPartId, other.LowerPartId, StringComparison.Ordinal) &&
               string.Equals(HandsPartId, other.HandsPartId, StringComparison.Ordinal) &&
               string.Equals(FeetPartId, other.FeetPartId, StringComparison.Ordinal) &&
               ActiveAccessoryIds.SequenceEqual(other.ActiveAccessoryIds, StringComparer.Ordinal) &&
               Colors == other.Colors;
    }

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(SilhouetteId, StringComparer.Ordinal);
        hash.Add(HeightScale);
        hash.Add(Face);
        hash.Add(UpperPartId, StringComparer.Ordinal);
        hash.Add(LowerPartId, StringComparer.Ordinal);
        hash.Add(HandsPartId, StringComparer.Ordinal);
        hash.Add(FeetPartId, StringComparer.Ordinal);
        foreach (var id in ActiveAccessoryIds)
        {
            hash.Add(id, StringComparer.Ordinal);
        }

        hash.Add(Colors);
        return hash.ToHashCode();
    }

    private CharacterAppearance(
        string silhouetteId,
        float heightScale,
        FaceConfig face,
        string upperPartId,
        string lowerPartId,
        string handsPartId,
        string feetPartId,
        IReadOnlyList<string> activeAccessoryIds,
        CharacterColorPalette colors)
    {
        SilhouetteId = silhouetteId;
        HeightScale = heightScale;
        Face = face;
        UpperPartId = upperPartId;
        LowerPartId = lowerPartId;
        HandsPartId = handsPartId;
        FeetPartId = feetPartId;
        ActiveAccessoryIds = activeAccessoryIds;
        Colors = colors;
    }

    public static Result<CharacterAppearance> Create(
        string? silhouetteId,
        float heightScale,
        FaceConfig face,
        string? upperPartId,
        string? lowerPartId,
        string? handsPartId,
        string? feetPartId,
        IEnumerable<string>? activeAccessoryIds,
        CharacterColorPalette colors)
    {
        if (!BodySilhouetteId.IsCanonical(silhouetteId))
        {
            return Result<CharacterAppearance>.Failure(ErrorCode.IncompatibleAsset, "silhouetteId");
        }

        if (!float.IsFinite(heightScale) || heightScale < MinHeightScale || heightScale > MaxHeightScale)
        {
            return Result<CharacterAppearance>.Failure(ErrorCode.InvalidHeightScale);
        }

        if (string.IsNullOrWhiteSpace(upperPartId) ||
            string.IsNullOrWhiteSpace(lowerPartId) ||
            string.IsNullOrWhiteSpace(handsPartId) ||
            string.IsNullOrWhiteSpace(feetPartId))
        {
            return Result<CharacterAppearance>.Failure(ErrorCode.AssetNotFound, "segment");
        }

        var normalizedAccessories = NormalizeAccessories(activeAccessoryIds);
        if (normalizedAccessories.Length > MaxAccessories)
        {
            return Result<CharacterAppearance>.Failure(ErrorCode.IncompatibleAsset, "activeAccessoryIds");
        }

        return Result<CharacterAppearance>.Success(new CharacterAppearance(
            silhouetteId!.Trim(),
            heightScale,
            face,
            upperPartId.Trim(),
            lowerPartId.Trim(),
            handsPartId.Trim(),
            feetPartId.Trim(),
            normalizedAccessories,
            colors));
    }

    public CharacterAppearance WithSilhouette(string silhouetteId) =>
        new(silhouetteId.Trim(), HeightScale, Face, UpperPartId, LowerPartId, HandsPartId, FeetPartId, ActiveAccessoryIds, Colors);

    public Result<CharacterAppearance> WithHeightScale(float heightScale) =>
        Create(SilhouetteId, heightScale, Face, UpperPartId, LowerPartId, HandsPartId, FeetPartId, ActiveAccessoryIds, Colors);

    public CharacterAppearance WithFace(FaceConfig face) =>
        new(SilhouetteId, HeightScale, face, UpperPartId, LowerPartId, HandsPartId, FeetPartId, ActiveAccessoryIds, Colors);

    public CharacterAppearance WithGarment(ModularSlot slot, string assetId) => slot switch
    {
        ModularSlot.Upper => new(SilhouetteId, HeightScale, Face, assetId.Trim(), LowerPartId, HandsPartId, FeetPartId, ActiveAccessoryIds, Colors),
        ModularSlot.Lower => new(SilhouetteId, HeightScale, Face, UpperPartId, assetId.Trim(), HandsPartId, FeetPartId, ActiveAccessoryIds, Colors),
        ModularSlot.Hands => new(SilhouetteId, HeightScale, Face, UpperPartId, LowerPartId, assetId.Trim(), FeetPartId, ActiveAccessoryIds, Colors),
        ModularSlot.Feet => new(SilhouetteId, HeightScale, Face, UpperPartId, LowerPartId, HandsPartId, assetId.Trim(), ActiveAccessoryIds, Colors),
        _ => throw new ArgumentOutOfRangeException(nameof(slot), slot, null)
    };

    public CharacterAppearance WithAccessories(IEnumerable<string> activeAccessoryIds) =>
        new(SilhouetteId, HeightScale, Face, UpperPartId, LowerPartId, HandsPartId, FeetPartId, NormalizeAccessories(activeAccessoryIds), Colors);

    public CharacterAppearance WithColors(CharacterColorPalette colors) =>
        new(SilhouetteId, HeightScale, Face, UpperPartId, LowerPartId, HandsPartId, FeetPartId, ActiveAccessoryIds, colors);

    public bool HasAccessory(string assetId) =>
        ActiveAccessoryIds.Any(id => string.Equals(id, assetId, StringComparison.Ordinal));

    private static string[] NormalizeAccessories(IEnumerable<string>? accessories)
    {
        if (accessories is null)
        {
            return [];
        }

        return accessories
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id.Trim())
            .Distinct(StringComparer.Ordinal)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray();
    }
}
