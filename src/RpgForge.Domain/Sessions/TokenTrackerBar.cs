using System.Text.Json.Serialization;
using RpgForge.Domain.Common;

namespace RpgForge.Domain.Sessions;

public sealed record TokenTrackerBar
{
    public const int MaxBarsPerToken = 2;
    public const int MaxLabelLength = 32;

    public Guid Id { get; }
    public string Label { get; }
    public int CurrentValue { get; }
    public int MaxValue { get; }
    public bool ShowOnMap { get; }

    [JsonConstructor]
    private TokenTrackerBar(
        Guid id,
        string label,
        int currentValue,
        int maxValue,
        bool showOnMap)
    {
        Id = id;
        Label = label;
        CurrentValue = currentValue;
        MaxValue = maxValue;
        ShowOnMap = showOnMap;
    }

    public static Result<TokenTrackerBar> Create(
        Guid id,
        string? rawLabel,
        int currentValue,
        int maxValue,
        bool showOnMap = true)
    {
        if (id == Guid.Empty)
        {
            return Result<TokenTrackerBar>.Failure(ErrorCode.TokenTrackerInvalid, "id");
        }

        var label = (rawLabel ?? string.Empty).Trim();
        if (label.Length == 0 || label.Length > MaxLabelLength)
        {
            return Result<TokenTrackerBar>.Failure(ErrorCode.TokenTrackerInvalid, "label");
        }

        if (maxValue < 1)
        {
            return Result<TokenTrackerBar>.Failure(ErrorCode.TokenTrackerInvalid, "maxValue");
        }

        return Result<TokenTrackerBar>.Success(new TokenTrackerBar(id, label, currentValue, maxValue, showOnMap));
    }

    public TokenTrackerBar CloneWithNewId(Guid newId) =>
        new(newId, Label, CurrentValue, MaxValue, ShowOnMap);
}
