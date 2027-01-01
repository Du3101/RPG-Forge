using System.Text.Json.Serialization;
using RpgForge.Domain.Common;

namespace RpgForge.Domain.Sessions;

public sealed record InitiativeEntry
{
    public const int MaxDisplayNameLength = 80;
    public const int MaxOrderLabelLength = 32;

    public Guid Id { get; }
    public Guid? LinkedTokenId { get; }
    public string DisplayName { get; }
    public int? NumericValue { get; }
    public string? OrderLabel { get; }

    [JsonConstructor]
    private InitiativeEntry(
        Guid id,
        Guid? linkedTokenId,
        string displayName,
        int? numericValue,
        string? orderLabel)
    {
        Id = id;
        LinkedTokenId = linkedTokenId;
        DisplayName = displayName;
        NumericValue = numericValue;
        OrderLabel = orderLabel;
    }

    public static Result<InitiativeEntry> Create(
        Guid id,
        Guid? linkedTokenId,
        string? rawDisplayName,
        int? numericValue = null,
        string? rawOrderLabel = null)
    {
        if (id == Guid.Empty)
        {
            return Result<InitiativeEntry>.Failure(ErrorCode.InitiativeEntryNotFound, "id");
        }

        var name = (rawDisplayName ?? string.Empty).Trim();
        if (name.Length == 0)
        {
            return Result<InitiativeEntry>.Failure(ErrorCode.InitiativeNameEmpty);
        }

        if (name.Length > MaxDisplayNameLength)
        {
            return Result<InitiativeEntry>.Failure(ErrorCode.TokenNameTooLong);
        }

        string? orderLabel = null;
        if (rawOrderLabel is not null)
        {
            var trimmed = rawOrderLabel.Trim();
            if (trimmed.Length > MaxOrderLabelLength)
            {
                return Result<InitiativeEntry>.Failure(ErrorCode.InitiativeOrderLabelTooLong);
            }

            orderLabel = trimmed.Length == 0 ? null : trimmed;
        }

        return Result<InitiativeEntry>.Success(new InitiativeEntry(id, linkedTokenId, name, numericValue, orderLabel));
    }
}

public sealed record InitiativeTrackerState
{
    public static InitiativeTrackerState Empty { get; } = new(1, null, Array.Empty<InitiativeEntry>());

    public int RoundNumber { get; }
    public Guid? ActiveEntryId { get; }
    public IReadOnlyList<InitiativeEntry> Entries { get; }

    [JsonConstructor]
    private InitiativeTrackerState(
        int roundNumber,
        Guid? activeEntryId,
        IReadOnlyList<InitiativeEntry> entries)
    {
        RoundNumber = roundNumber;
        ActiveEntryId = activeEntryId;
        Entries = entries;
    }

    public static Result<InitiativeTrackerState> Create(
        int roundNumber,
        Guid? activeEntryId,
        IReadOnlyList<InitiativeEntry>? entries)
    {
        if (roundNumber < 1)
        {
            return Result<InitiativeTrackerState>.Failure(ErrorCode.SessionFileCorrupted, "initiative.roundNumber");
        }

        var list = (entries ?? Array.Empty<InitiativeEntry>()).ToArray();
        var ids = new HashSet<Guid>();
        foreach (var entry in list)
        {
            if (entry is null || !ids.Add(entry.Id))
            {
                return Result<InitiativeTrackerState>.Failure(ErrorCode.SessionFileCorrupted, "initiative.entries");
            }
        }

        var normalizedActive = activeEntryId is not null && ids.Contains(activeEntryId.Value)
            ? activeEntryId
            : null;

        return Result<InitiativeTrackerState>.Success(new InitiativeTrackerState(roundNumber, normalizedActive, list));
    }

    public InitiativeTrackerState AddEntry(InitiativeEntry entry)
    {
        var list = Entries.ToList();
        list.Add(entry);
        var active = ActiveEntryId ?? entry.Id;
        return new(RoundNumber, active, list);
    }

    public Result<InitiativeTrackerState> UpdateEntry(
        Guid entryId,
        string? rawDisplayName,
        int? numericValue,
        string? rawOrderLabel)
    {
        var idx = FindIndex(entryId);
        if (idx < 0)
        {
            return Result<InitiativeTrackerState>.Failure(ErrorCode.InitiativeEntryNotFound);
        }

        var existing = Entries[idx];
        var updated = InitiativeEntry.Create(existing.Id, existing.LinkedTokenId, rawDisplayName, numericValue, rawOrderLabel);
        if (!updated.IsSuccess)
        {
            return Result<InitiativeTrackerState>.Failure(updated.Error!);
        }

        var list = Entries.ToList();
        list[idx] = updated.Value!;
        return Result<InitiativeTrackerState>.Success(new(RoundNumber, ActiveEntryId, list));
    }

    public Result<InitiativeTrackerState> RemoveEntry(Guid entryId)
    {
        var idx = FindIndex(entryId);
        if (idx < 0)
        {
            return Result<InitiativeTrackerState>.Failure(ErrorCode.InitiativeEntryNotFound);
        }

        return Result<InitiativeTrackerState>.Success(RemoveAtIndex(Entries.ToList(), idx, RoundNumber, ActiveEntryId));
    }

    public InitiativeTrackerState RemoveLinkedToken(Guid tokenId)
    {
        var list = Entries.ToList();
        var round = RoundNumber;
        var active = ActiveEntryId;
        var changed = false;

        for (var i = list.Count - 1; i >= 0; i--)
        {
            if (list[i].LinkedTokenId == tokenId)
            {
                var updated = RemoveAtIndex(list, i, round, active);
                list = updated.Entries.ToList();
                round = updated.RoundNumber;
                active = updated.ActiveEntryId;
                changed = true;
            }
        }

        return changed ? new(round, active, list) : this;
    }

    public InitiativeTrackerState KeepOnlyLinkedTokensIn(IReadOnlySet<Guid> keptTokenIds)
    {
        var list = Entries.ToList();
        var round = RoundNumber;
        var active = ActiveEntryId;
        var changed = false;

        for (var i = list.Count - 1; i >= 0; i--)
        {
            if (list[i].LinkedTokenId is Guid tid && !keptTokenIds.Contains(tid))
            {
                var updated = RemoveAtIndex(list, i, round, active);
                list = updated.Entries.ToList();
                round = updated.RoundNumber;
                active = updated.ActiveEntryId;
                changed = true;
            }
        }

        return changed ? new(round, active, list) : this;
    }

    public Result<InitiativeTrackerState> Reorder(InitiativeMutationKind kind, Guid? entryId = null)
    {
        if (Entries.Count == 0)
        {
            return Result<InitiativeTrackerState>.Success(this);
        }

        var list = Entries.ToList();
        switch (kind)
        {
            case InitiativeMutationKind.SortByNumericDescending:
                var sorted = list
                    .Select((entry, index) => (entry, index))
                    .OrderByDescending(x => x.entry.NumericValue.HasValue)
                    .ThenByDescending(x => x.entry.NumericValue ?? int.MinValue)
                    .ThenBy(x => x.index)
                    .Select(x => x.entry)
                    .ToList();
                return Result<InitiativeTrackerState>.Success(new(RoundNumber, ActiveEntryId, sorted));

            case InitiativeMutationKind.MoveUp:
            {
                if (entryId is null) return Result<InitiativeTrackerState>.Failure(ErrorCode.InitiativeEntryNotFound);
                var idx = FindIndex(entryId.Value);
                if (idx < 0) return Result<InitiativeTrackerState>.Failure(ErrorCode.InitiativeEntryNotFound);
                if (idx == 0) return Result<InitiativeTrackerState>.Success(this);
                (list[idx - 1], list[idx]) = (list[idx], list[idx - 1]);
                return Result<InitiativeTrackerState>.Success(new(RoundNumber, ActiveEntryId, list));
            }

            case InitiativeMutationKind.MoveDown:
            {
                if (entryId is null) return Result<InitiativeTrackerState>.Failure(ErrorCode.InitiativeEntryNotFound);
                var idx = FindIndex(entryId.Value);
                if (idx < 0) return Result<InitiativeTrackerState>.Failure(ErrorCode.InitiativeEntryNotFound);
                if (idx == list.Count - 1) return Result<InitiativeTrackerState>.Success(this);
                (list[idx], list[idx + 1]) = (list[idx + 1], list[idx]);
                return Result<InitiativeTrackerState>.Success(new(RoundNumber, ActiveEntryId, list));
            }

            default:
                return Result<InitiativeTrackerState>.Failure(ErrorCode.InitiativeEntryNotFound);
        }
    }

    public InitiativeTrackerState AdvanceTurn(TurnAdvanceDirection direction)
    {
        if (Entries.Count == 0)
        {
            return new(Math.Max(1, RoundNumber), null, Entries);
        }

        var currentIdx = ActiveEntryId is null ? -1 : FindIndex(ActiveEntryId.Value);
        if (direction == TurnAdvanceDirection.Next)
        {
            if (currentIdx < 0)
            {
                return new(RoundNumber, Entries[0].Id, Entries);
            }

            if (currentIdx + 1 < Entries.Count)
            {
                return new(RoundNumber, Entries[currentIdx + 1].Id, Entries);
            }

            return new(RoundNumber + 1, Entries[0].Id, Entries);
        }

        // Previous
        if (currentIdx < 0)
        {
            return new(RoundNumber, Entries[0].Id, Entries);
        }

        if (currentIdx > 0)
        {
            return new(RoundNumber, Entries[currentIdx - 1].Id, Entries);
        }

        if (RoundNumber > 1)
        {
            return new(RoundNumber - 1, Entries[^1].Id, Entries);
        }

        // Clamp at Round 1, index 0.
        return new(1, Entries[0].Id, Entries);
    }

    public InitiativeTrackerState Reset() => Empty;

    public bool StructurallyEquals(InitiativeTrackerState? other)
    {
        if (other is null) return false;
        if (ReferenceEquals(this, other)) return true;

        return RoundNumber == other.RoundNumber &&
               ActiveEntryId == other.ActiveEntryId &&
               Entries.SequenceEqual(other.Entries);
    }

    private int FindIndex(Guid entryId)
    {
        for (var i = 0; i < Entries.Count; i++)
        {
            if (Entries[i].Id == entryId) return i;
        }

        return -1;
    }

    private static InitiativeTrackerState RemoveAtIndex(
        List<InitiativeEntry> list,
        int idx,
        int roundNumber,
        Guid? activeEntryId)
    {
        var removedId = list[idx].Id;
        list.RemoveAt(idx);

        if (list.Count == 0)
        {
            return new(Math.Max(1, roundNumber), null, list);
        }

        if (activeEntryId == removedId)
        {
            var nextIdx = idx < list.Count ? idx : idx - 1;
            return new(roundNumber, list[nextIdx].Id, list);
        }

        return new(roundNumber, activeEntryId, list);
    }
}
