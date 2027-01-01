using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;
using RpgForge.Domain.Scenes;

namespace RpgForge.Domain.Sessions;

public sealed record SessionToken
{
    public const int MaxNameLength = 80;
    public const int MaxNotesLength = 2000;
    public const int MaxConditions = 12;
    public const int MaxConditionLength = 32;
    public const float MinScale = 0.25f;
    public const float MaxScale = 4.0f;
    public const float MinXZ = -100.0f;
    public const float MaxXZ = 100.0f;
    public const float MinY = -2.0f;
    public const float MaxY = 20.0f;

    public Guid Id { get; }
    public SessionTokenSourceKind SourceKind { get; }
    public string SourceId { get; }
    public string DisplayName { get; }
    public Guid FloorId { get; }
    public Vec3Value Position { get; }
    public float RotationYDeg { get; }
    public float Scale { get; }
    public CharacterPose Pose { get; }
    public bool IsVisible { get; }
    public HexColor? TintColorHex { get; }
    public string Notes { get; }
    public IReadOnlyList<TokenTrackerBar> TrackerBars { get; }
    public IReadOnlyList<string> Conditions { get; }
    public Guid? OwnerActorId { get; }

    [JsonConstructor]
    private SessionToken(
        Guid id,
        SessionTokenSourceKind sourceKind,
        string sourceId,
        string displayName,
        Guid floorId,
        Vec3Value position,
        float rotationYDeg,
        float scale,
        CharacterPose pose,
        bool isVisible,
        HexColor? tintColorHex,
        string notes,
        IReadOnlyList<TokenTrackerBar> trackerBars,
        IReadOnlyList<string> conditions,
        Guid? ownerActorId)
    {
        Id = id;
        SourceKind = sourceKind;
        SourceId = sourceId;
        DisplayName = displayName;
        FloorId = floorId;
        Position = position;
        RotationYDeg = NormalizeYaw(rotationYDeg);
        Scale = scale;
        Pose = pose;
        IsVisible = isVisible;
        TintColorHex = tintColorHex;
        Notes = notes;
        TrackerBars = trackerBars;
        Conditions = conditions;
        OwnerActorId = ownerActorId;
    }

    public static Result<string> ValidateDisplayName(string? rawName)
    {
        var trimmed = (rawName ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return Result<string>.Failure(ErrorCode.TokenNameEmpty);
        }

        if (trimmed.Length > MaxNameLength)
        {
            return Result<string>.Failure(ErrorCode.TokenNameTooLong);
        }

        return Result<string>.Success(trimmed);
    }

    public static Result<Vec3Value> ValidatePosition(Vec3Value position)
    {
        if (!float.IsFinite(position.X) || !float.IsFinite(position.Y) || !float.IsFinite(position.Z))
        {
            return Result<Vec3Value>.Failure(ErrorCode.TokenInvalidPosition);
        }

        if (position.X < MinXZ || position.X > MaxXZ ||
            position.Z < MinXZ || position.Z > MaxXZ ||
            position.Y < MinY || position.Y > MaxY)
        {
            return Result<Vec3Value>.Failure(ErrorCode.TokenInvalidPosition);
        }

        return Result<Vec3Value>.Success(position);
    }

    public static Result<float> ValidateScale(float scale)
    {
        if (!float.IsFinite(scale) || scale < MinScale || scale > MaxScale)
        {
            return Result<float>.Failure(ErrorCode.TokenInvalidScale);
        }

        return Result<float>.Success(scale);
    }

    public static Result<string> ValidateNotes(string? rawNotes)
    {
        var notes = rawNotes ?? string.Empty;
        if (notes.Length > MaxNotesLength)
        {
            return Result<string>.Failure(ErrorCode.TokenNotesTooLong);
        }

        return Result<string>.Success(notes);
    }

    public static Result<IReadOnlyList<TokenTrackerBar>> ValidateTrackerBars(IReadOnlyList<TokenTrackerBar>? bars)
    {
        if (bars is null || bars.Count == 0)
        {
            return Result<IReadOnlyList<TokenTrackerBar>>.Success(Array.Empty<TokenTrackerBar>());
        }

        if (bars.Count > TokenTrackerBar.MaxBarsPerToken)
        {
            return Result<IReadOnlyList<TokenTrackerBar>>.Failure(ErrorCode.TokenTrackerLimitExceeded);
        }

        var ids = new HashSet<Guid>();
        var list = new List<TokenTrackerBar>(bars.Count);
        foreach (var bar in bars)
        {
            if (bar is null || !ids.Add(bar.Id))
            {
                return Result<IReadOnlyList<TokenTrackerBar>>.Failure(ErrorCode.TokenTrackerInvalid);
            }

            var validated = TokenTrackerBar.Create(bar.Id, bar.Label, bar.CurrentValue, bar.MaxValue, bar.ShowOnMap);
            if (!validated.IsSuccess)
            {
                return Result<IReadOnlyList<TokenTrackerBar>>.Failure(validated.Error!);
            }

            list.Add(validated.Value!);
        }

        return Result<IReadOnlyList<TokenTrackerBar>>.Success(list);
    }

    public static Result<IReadOnlyList<string>> ValidateConditions(IReadOnlyList<string>? conditions)
    {
        if (conditions is null || conditions.Count == 0)
        {
            return Result<IReadOnlyList<string>>.Success(Array.Empty<string>());
        }

        if (conditions.Count > MaxConditions)
        {
            return Result<IReadOnlyList<string>>.Failure(ErrorCode.TokenConditionLimitExceeded);
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var list = new List<string>(conditions.Count);
        foreach (var raw in conditions)
        {
            var trimmed = (raw ?? string.Empty).Trim();
            if (trimmed.Length == 0)
            {
                return Result<IReadOnlyList<string>>.Failure(ErrorCode.TokenConditionEmpty);
            }

            if (trimmed.Length > MaxConditionLength)
            {
                return Result<IReadOnlyList<string>>.Failure(ErrorCode.TokenConditionTooLong);
            }

            if (!seen.Add(trimmed))
            {
                return Result<IReadOnlyList<string>>.Failure(ErrorCode.TokenConditionDuplicate);
            }

            list.Add(trimmed);
        }

        return Result<IReadOnlyList<string>>.Success(list);
    }

    public static Result<SessionToken> Create(
        Guid id,
        SessionTokenSourceKind sourceKind,
        string? sourceId,
        string? rawDisplayName,
        Guid floorId,
        Vec3Value position,
        float rotationYDeg = 0.0f,
        float scale = 1.0f,
        CharacterPose pose = CharacterPose.Idle,
        bool isVisible = true,
        HexColor? tintColorHex = null,
        string? notes = null,
        IReadOnlyList<TokenTrackerBar>? trackerBars = null,
        IReadOnlyList<string>? conditions = null,
        Guid? ownerActorId = null)
    {
        if (id == Guid.Empty || floorId == Guid.Empty || !Enum.IsDefined(sourceKind) || !Enum.IsDefined(pose))
        {
            return Result<SessionToken>.Failure(ErrorCode.SessionFileCorrupted, "token");
        }

        var trimmedSource = (sourceId ?? string.Empty).Trim();
        if (trimmedSource.Length == 0)
        {
            return Result<SessionToken>.Failure(ErrorCode.SessionFileCorrupted, "token.sourceId");
        }

        var nameRes = ValidateDisplayName(rawDisplayName);
        if (!nameRes.IsSuccess) return Result<SessionToken>.Failure(nameRes.Error!);

        var posRes = ValidatePosition(position);
        if (!posRes.IsSuccess) return Result<SessionToken>.Failure(posRes.Error!);

        if (!float.IsFinite(rotationYDeg))
        {
            return Result<SessionToken>.Failure(ErrorCode.TokenInvalidPosition, "rotationYDeg");
        }

        var scaleRes = ValidateScale(scale);
        if (!scaleRes.IsSuccess) return Result<SessionToken>.Failure(scaleRes.Error!);

        var notesRes = ValidateNotes(notes);
        if (!notesRes.IsSuccess) return Result<SessionToken>.Failure(notesRes.Error!);

        var barsRes = ValidateTrackerBars(trackerBars);
        if (!barsRes.IsSuccess) return Result<SessionToken>.Failure(barsRes.Error!);

        var condRes = ValidateConditions(conditions);
        if (!condRes.IsSuccess) return Result<SessionToken>.Failure(condRes.Error!);

        var effectivePose = sourceKind == SessionTokenSourceKind.ProjectCharacter ? pose : CharacterPose.Idle;

        return Result<SessionToken>.Success(new SessionToken(
            id,
            sourceKind,
            trimmedSource,
            nameRes.Value!,
            floorId,
            posRes.Value!,
            rotationYDeg,
            scaleRes.Value!,
            effectivePose,
            isVisible,
            tintColorHex,
            notesRes.Value!,
            barsRes.Value!,
            condRes.Value!,
            ownerActorId));
    }

    public static float NormalizeYaw(float yawDeg)
    {
        var normalized = yawDeg % 360.0f;
        if (normalized < 0.0f)
        {
            normalized += 360.0f;
        }

        return normalized >= 360.0f ? 0.0f : normalized;
    }

    public static Vec3Value ClampPosition(Vec3Value pos) => new(
        Math.Clamp(pos.X, MinXZ, MaxXZ),
        Math.Clamp(pos.Y, MinY, MaxY),
        Math.Clamp(pos.Z, MinXZ, MaxXZ));

    public static string BuildDuplicateDisplayName(string sourceName, string copyWord, IReadOnlyCollection<string> existingNames)
    {
        var word = string.IsNullOrWhiteSpace(copyWord) ? "Cópia" : copyWord.Trim();
        var escaped = Regex.Escape(word);
        var stripped = Regex.Replace(sourceName.Trim(), $@"\s*\({escaped}(?:\s+\d+)?\)$", string.Empty, RegexOptions.IgnoreCase).Trim();
        if (string.IsNullOrWhiteSpace(stripped))
        {
            stripped = sourceName.Trim();
        }

        var taken = new HashSet<string>(existingNames, StringComparer.OrdinalIgnoreCase);
        for (var n = 1; n < 10_000; n++)
        {
            var tag = n == 1 ? $" ({word})" : $" ({word} {n})";
            var maxBase = Math.Max(1, MaxNameLength - tag.Length);
            var basePart = stripped.Length > maxBase ? stripped[..maxBase].TrimEnd() : stripped;
            var candidate = $"{basePart}{tag}";
            if (!taken.Contains(candidate))
            {
                return candidate;
            }
        }

        return $"{stripped[..Math.Min(stripped.Length, MaxNameLength - 6)].TrimEnd()} ({word})";
    }

    public SessionToken Duplicate(
        Guid newTokenId,
        Func<Guid> barIdFactory,
        string copyWord,
        IReadOnlyCollection<string> existingNames)
    {
        var newName = BuildDuplicateDisplayName(DisplayName, copyWord, existingNames);
        var shifted = ClampPosition(new Vec3Value(Position.X + 1.0f, Position.Y, Position.Z));
        var clonedBars = TrackerBars.Select(b => b.CloneWithNewId(barIdFactory())).ToArray();
        var clonedConditions = Conditions.ToArray();

        return new SessionToken(
            newTokenId,
            SourceKind,
            SourceId,
            newName,
            FloorId,
            shifted,
            RotationYDeg,
            Scale,
            Pose,
            IsVisible,
            TintColorHex,
            Notes,
            clonedBars,
            clonedConditions,
            OwnerActorId);
    }

    public bool StructurallyEquals(SessionToken? other)
    {
        if (other is null) return false;
        if (ReferenceEquals(this, other)) return true;

        return Id == other.Id &&
               SourceKind == other.SourceKind &&
               string.Equals(SourceId, other.SourceId, StringComparison.Ordinal) &&
               string.Equals(DisplayName, other.DisplayName, StringComparison.Ordinal) &&
               FloorId == other.FloorId &&
               Position == other.Position &&
               RotationYDeg.Equals(other.RotationYDeg) &&
               Scale.Equals(other.Scale) &&
               Pose == other.Pose &&
               IsVisible == other.IsVisible &&
               TintColorHex == other.TintColorHex &&
               string.Equals(Notes, other.Notes, StringComparison.Ordinal) &&
               OwnerActorId == other.OwnerActorId &&
               TrackerBars.SequenceEqual(other.TrackerBars) &&
               Conditions.SequenceEqual(other.Conditions, StringComparer.Ordinal);
    }

    public SessionToken WithPosition(Vec3Value position) =>
        new(Id, SourceKind, SourceId, DisplayName, FloorId, position, RotationYDeg, Scale, Pose, IsVisible, TintColorHex, Notes, TrackerBars, Conditions, OwnerActorId);

    public SessionToken WithRotation(float rotationYDeg) =>
        new(Id, SourceKind, SourceId, DisplayName, FloorId, Position, rotationYDeg, Scale, Pose, IsVisible, TintColorHex, Notes, TrackerBars, Conditions, OwnerActorId);

    public SessionToken WithFloorAndPosition(Guid floorId, Vec3Value position) =>
        new(Id, SourceKind, SourceId, DisplayName, floorId, position, RotationYDeg, Scale, Pose, IsVisible, TintColorHex, Notes, TrackerBars, Conditions, OwnerActorId);

    public SessionToken WithDetails(string displayName, float scale, HexColor? tintColorHex, string notes) =>
        new(Id, SourceKind, SourceId, displayName, FloorId, Position, RotationYDeg, scale, Pose, IsVisible, tintColorHex, notes, TrackerBars, Conditions, OwnerActorId);

    public SessionToken WithDisplayName(string displayName) =>
        new(Id, SourceKind, SourceId, displayName, FloorId, Position, RotationYDeg, Scale, Pose, IsVisible, TintColorHex, Notes, TrackerBars, Conditions, OwnerActorId);

    public SessionToken WithPose(CharacterPose pose) =>
        new(Id, SourceKind, SourceId, DisplayName, FloorId, Position, RotationYDeg, Scale, SourceKind == SessionTokenSourceKind.ProjectCharacter ? pose : CharacterPose.Idle, IsVisible, TintColorHex, Notes, TrackerBars, Conditions, OwnerActorId);

    public SessionToken WithVisibility(bool isVisible) =>
        new(Id, SourceKind, SourceId, DisplayName, FloorId, Position, RotationYDeg, Scale, Pose, isVisible, TintColorHex, Notes, TrackerBars, Conditions, OwnerActorId);

    public SessionToken WithTrackerBars(IReadOnlyList<TokenTrackerBar> trackerBars) =>
        new(Id, SourceKind, SourceId, DisplayName, FloorId, Position, RotationYDeg, Scale, Pose, IsVisible, TintColorHex, Notes, trackerBars, Conditions, OwnerActorId);

    public SessionToken WithConditions(IReadOnlyList<string> conditions) =>
        new(Id, SourceKind, SourceId, DisplayName, FloorId, Position, RotationYDeg, Scale, Pose, IsVisible, TintColorHex, Notes, TrackerBars, conditions, OwnerActorId);
}
