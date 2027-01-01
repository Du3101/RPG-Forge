namespace RpgForge.Domain.Dice;

public static class DiceEvaluationLimits
{
    public const int MaxExpressionLength = 256;
    public const int MaxParenthesisDepth = 16;
    public const int MinDicePerGroup = 1;
    public const int MaxDicePerGroup = 100;
    public const int MinFaces = 2;
    public const int MaxFaces = 1000;
    public const int MaxTotalDicePerExpression = 200;
    public const int MaxLabelLength = 80;
    public const int MaxHistoryEntries = 300;
}

public enum DiceSelectionMode
{
    None,
    KeepHighest,
    KeepLowest,
    DropHighest,
    DropLowest
}

public sealed record IndividualDieRoll(
    int Index,
    int Value,
    int Faces,
    bool IsKept,
    bool IsNaturalMin,
    bool IsNaturalMax);

public sealed record DiceGroupRollResult(
    string ExpressionFragment,
    int DiceCount,
    int Faces,
    DiceSelectionMode SelectionMode,
    int SelectionCount,
    IReadOnlyList<IndividualDieRoll> Rolls,
    long Subtotal);

public sealed record DiceRollResult(
    Guid Id,
    DateTimeOffset TimestampUtc,
    Guid? ActorId,
    string RawExpression,
    string NormalizedExpression,
    string? Label,
    IReadOnlyList<DiceGroupRollResult> Groups,
    long Total,
    string Breakdown);

public interface IDiceRandomSource
{
    /// <summary>Returns a uniformly distributed integer in [1, faces].</summary>
    int RollDie(int faces);
}
