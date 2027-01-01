using System.Text.RegularExpressions;
using RpgForge.Domain.Common;
using RpgForge.Domain.Dice;
using RpgForge.Domain.Scenes;

namespace RpgForge.Domain.Sessions;

public sealed record SessionSummary(
    Guid Id,
    string Name,
    Guid ActiveSceneId,
    string ActiveSceneName,
    bool IsActiveSceneMissing,
    int TokenCount,
    DateTimeOffset UpdatedAtUtc);

public sealed record SessionDocument
{
    public const int CurrentSchemaVersion = 1;
    public const int MaxNameLength = 80;

    public int SchemaVersion { get; }
    public Guid Id { get; }
    public string Name { get; }
    public DateTimeOffset CreatedAtUtc { get; }
    public DateTimeOffset UpdatedAtUtc { get; }
    public Guid ActiveSceneId { get; }
    public string LastKnownSceneName { get; }
    public IReadOnlyList<SessionToken> Tokens { get; }
    public SessionSceneOverrides SceneOverrides { get; }
    public TacticalGridConfig TacticalGrid { get; }
    public TokenHudDensityMode HudDensityMode { get; }
    public InitiativeTrackerState Initiative { get; }
    public IReadOnlyList<DiceRollResult> DiceHistory { get; }

    private SessionDocument(
        int schemaVersion,
        Guid id,
        string name,
        DateTimeOffset createdAtUtc,
        DateTimeOffset updatedAtUtc,
        Guid activeSceneId,
        string lastKnownSceneName,
        IReadOnlyList<SessionToken> tokens,
        SessionSceneOverrides sceneOverrides,
        TacticalGridConfig tacticalGrid,
        TokenHudDensityMode hudDensityMode,
        InitiativeTrackerState initiative,
        IReadOnlyList<DiceRollResult> diceHistory)
    {
        SchemaVersion = schemaVersion;
        Id = id;
        Name = name;
        CreatedAtUtc = createdAtUtc;
        UpdatedAtUtc = updatedAtUtc;
        ActiveSceneId = activeSceneId;
        LastKnownSceneName = lastKnownSceneName;
        Tokens = tokens;
        SceneOverrides = sceneOverrides;
        TacticalGrid = tacticalGrid;
        HudDensityMode = hudDensityMode;
        Initiative = initiative;
        DiceHistory = diceHistory;
    }

    public static Result<string> ValidateName(string? rawName)
    {
        var trimmed = (rawName ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return Result<string>.Failure(ErrorCode.SessionNameEmpty);
        }

        if (trimmed.Length > MaxNameLength)
        {
            return Result<string>.Failure(ErrorCode.SessionNameTooLong);
        }

        return Result<string>.Success(trimmed);
    }

    public static Result<SessionDocument> Create(
        Guid id,
        string? rawName,
        DateTimeOffset createdAtUtc,
        DateTimeOffset updatedAtUtc,
        Guid activeSceneId,
        string? lastKnownSceneName,
        IReadOnlyList<SessionToken>? tokens = null,
        SessionSceneOverrides? sceneOverrides = null,
        TacticalGridConfig? tacticalGrid = null,
        TokenHudDensityMode hudDensityMode = TokenHudDensityMode.AllTokens,
        InitiativeTrackerState? initiative = null,
        IReadOnlyList<DiceRollResult>? diceHistory = null,
        int schemaVersion = CurrentSchemaVersion)
    {
        if (schemaVersion != CurrentSchemaVersion)
        {
            return Result<SessionDocument>.Failure(ErrorCode.UnsupportedSchemaVersion);
        }

        if (id == Guid.Empty)
        {
            return Result<SessionDocument>.Failure(ErrorCode.SessionFileCorrupted, "id");
        }

        var nameRes = ValidateName(rawName);
        if (!nameRes.IsSuccess)
        {
            return Result<SessionDocument>.Failure(nameRes.Error!);
        }

        if (activeSceneId == Guid.Empty)
        {
            return Result<SessionDocument>.Failure(ErrorCode.SessionRequiresScene);
        }

        if (!Enum.IsDefined(hudDensityMode))
        {
            return Result<SessionDocument>.Failure(ErrorCode.SessionFileCorrupted, "hudDensityMode");
        }

        var createdUtc = createdAtUtc.ToUniversalTime();
        var updatedUtc = updatedAtUtc.ToUniversalTime();
        if (updatedUtc < createdUtc)
        {
            return Result<SessionDocument>.Failure(ErrorCode.SessionFileCorrupted, "updatedAtUtc");
        }

        var tokenList = (tokens ?? Array.Empty<SessionToken>()).ToArray();
        var tokenIds = new HashSet<Guid>();
        foreach (var token in tokenList)
        {
            if (token is null || !tokenIds.Add(token.Id))
            {
                return Result<SessionDocument>.Failure(ErrorCode.SessionFileCorrupted, "tokens");
            }
        }

        var safeSceneName = string.IsNullOrWhiteSpace(lastKnownSceneName)
            ? string.Empty
            : lastKnownSceneName.Trim();
        if (safeSceneName.Length > SceneDocument.MaxNameLength)
        {
            safeSceneName = safeSceneName[..SceneDocument.MaxNameLength];
        }

        var cappedHistory = CapDiceHistory(diceHistory ?? Array.Empty<DiceRollResult>());

        return Result<SessionDocument>.Success(new SessionDocument(
            schemaVersion,
            id,
            nameRes.Value!,
            createdUtc,
            updatedUtc,
            activeSceneId,
            safeSceneName,
            tokenList,
            sceneOverrides ?? SessionSceneOverrides.Empty,
            tacticalGrid ?? TacticalGridConfig.Default,
            hudDensityMode,
            initiative ?? InitiativeTrackerState.Empty,
            cappedHistory));
    }

    public SessionSummary ToSummary(IReadOnlyDictionary<Guid, string>? availableScenesById = null)
    {
        var isMissing = availableScenesById is not null && !availableScenesById.ContainsKey(ActiveSceneId);
        var sceneName = availableScenesById is not null && availableScenesById.TryGetValue(ActiveSceneId, out var liveName)
            ? liveName
            : LastKnownSceneName;

        return new SessionSummary(
            Id,
            Name,
            ActiveSceneId,
            sceneName,
            isMissing,
            Tokens.Count,
            UpdatedAtUtc);
    }

    public bool StructurallyEquals(SessionDocument? other, bool includeDiceHistory = true)
    {
        if (other is null) return false;
        if (ReferenceEquals(this, other)) return true;

        var baseMatch =
            SchemaVersion == other.SchemaVersion &&
            Id == other.Id &&
            string.Equals(Name, other.Name, StringComparison.Ordinal) &&
            ActiveSceneId == other.ActiveSceneId &&
            string.Equals(LastKnownSceneName, other.LastKnownSceneName, StringComparison.Ordinal) &&
            TacticalGrid == other.TacticalGrid &&
            HudDensityMode == other.HudDensityMode &&
            SceneOverrides.StructurallyEquals(other.SceneOverrides) &&
            Initiative.StructurallyEquals(other.Initiative) &&
            Tokens.Count == other.Tokens.Count;

        if (!baseMatch) return false;

        for (var i = 0; i < Tokens.Count; i++)
        {
            if (!Tokens[i].StructurallyEquals(other.Tokens[i]))
            {
                return false;
            }
        }

        if (!includeDiceHistory) return true;

        if (DiceHistory.Count != other.DiceHistory.Count) return false;
        for (var i = 0; i < DiceHistory.Count; i++)
        {
            if (DiceHistory[i].Id != other.DiceHistory[i].Id)
            {
                return false;
            }
        }

        return true;
    }

    public SessionDocument WithUpdatedTimestamp(DateTimeOffset updatedAtUtc)
    {
        var utc = updatedAtUtc.ToUniversalTime();
        var clamped = utc < CreatedAtUtc ? CreatedAtUtc : utc;
        return new(SchemaVersion, Id, Name, CreatedAtUtc, clamped, ActiveSceneId, LastKnownSceneName, Tokens, SceneOverrides, TacticalGrid, HudDensityMode, Initiative, DiceHistory);
    }

    public SessionDocument WithName(string name) =>
        new(SchemaVersion, Id, name, CreatedAtUtc, UpdatedAtUtc, ActiveSceneId, LastKnownSceneName, Tokens, SceneOverrides, TacticalGrid, HudDensityMode, Initiative, DiceHistory);

    public SessionDocument WithTokens(IReadOnlyList<SessionToken> tokens) =>
        new(SchemaVersion, Id, Name, CreatedAtUtc, UpdatedAtUtc, ActiveSceneId, LastKnownSceneName, tokens, SceneOverrides, TacticalGrid, HudDensityMode, Initiative, DiceHistory);

    public SessionDocument WithTokensAndInitiative(IReadOnlyList<SessionToken> tokens, InitiativeTrackerState initiative) =>
        new(SchemaVersion, Id, Name, CreatedAtUtc, UpdatedAtUtc, ActiveSceneId, LastKnownSceneName, tokens, SceneOverrides, TacticalGrid, HudDensityMode, initiative, DiceHistory);

    public SessionDocument WithSceneOverrides(SessionSceneOverrides overrides) =>
        new(SchemaVersion, Id, Name, CreatedAtUtc, UpdatedAtUtc, ActiveSceneId, LastKnownSceneName, Tokens, overrides, TacticalGrid, HudDensityMode, Initiative, DiceHistory);

    public SessionDocument WithTacticalGrid(TacticalGridConfig grid, TokenHudDensityMode? hudDensityMode = null) =>
        new(SchemaVersion, Id, Name, CreatedAtUtc, UpdatedAtUtc, ActiveSceneId, LastKnownSceneName, Tokens, SceneOverrides, grid, hudDensityMode ?? HudDensityMode, Initiative, DiceHistory);

    public SessionDocument WithHudDensityMode(TokenHudDensityMode hudDensityMode) =>
        new(SchemaVersion, Id, Name, CreatedAtUtc, UpdatedAtUtc, ActiveSceneId, LastKnownSceneName, Tokens, SceneOverrides, TacticalGrid, hudDensityMode, Initiative, DiceHistory);

    public SessionDocument WithInitiative(InitiativeTrackerState initiative) =>
        new(SchemaVersion, Id, Name, CreatedAtUtc, UpdatedAtUtc, ActiveSceneId, LastKnownSceneName, Tokens, SceneOverrides, TacticalGrid, HudDensityMode, initiative, DiceHistory);

    public SessionDocument WithSwitchedScene(
        Guid newSceneId,
        string newSceneName,
        IReadOnlyList<SessionToken> keptTokens,
        InitiativeTrackerState updatedInitiative) =>
        new(SchemaVersion, Id, Name, CreatedAtUtc, UpdatedAtUtc, newSceneId, newSceneName, keptTokens, SessionSceneOverrides.Empty, TacticalGrid, HudDensityMode, updatedInitiative, DiceHistory);

    public SessionDocument WithDiceRollAdded(DiceRollResult roll)
    {
        var updated = new List<DiceRollResult>(DiceHistory.Count + 1);
        updated.AddRange(DiceHistory);
        updated.Add(roll);
        return new(SchemaVersion, Id, Name, CreatedAtUtc, UpdatedAtUtc, ActiveSceneId, LastKnownSceneName, Tokens, SceneOverrides, TacticalGrid, HudDensityMode, Initiative, CapDiceHistory(updated));
    }

    public SessionDocument WithDiceHistory(IReadOnlyList<DiceRollResult> diceHistory) =>
        new(SchemaVersion, Id, Name, CreatedAtUtc, UpdatedAtUtc, ActiveSceneId, LastKnownSceneName, Tokens, SceneOverrides, TacticalGrid, HudDensityMode, Initiative, CapDiceHistory(diceHistory));

    public SessionDocument WithClearedDiceHistory() =>
        new(SchemaVersion, Id, Name, CreatedAtUtc, UpdatedAtUtc, ActiveSceneId, LastKnownSceneName, Tokens, SceneOverrides, TacticalGrid, HudDensityMode, Initiative, Array.Empty<DiceRollResult>());

    public static IReadOnlyList<DiceRollResult> CapDiceHistory(IReadOnlyList<DiceRollResult> entries)
    {
        if (entries.Count <= DiceEvaluationLimits.MaxHistoryEntries)
        {
            return entries.ToArray();
        }

        var skip = entries.Count - DiceEvaluationLimits.MaxHistoryEntries;
        return entries.Skip(skip).ToArray();
    }

    public static string BuildUniqueCopyName(string sourceName, string copyWord, IReadOnlyCollection<string> existingNames)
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
}
