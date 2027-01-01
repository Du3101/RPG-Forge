using RpgForge.Application.Abstractions;
using RpgForge.Domain.Common;
using RpgForge.Domain.Dice;

namespace RpgForge.Application.Services;

public sealed class DiceRollerService : IDiceRollerService
{
    private readonly SafeDiceExpressionEvaluator _evaluator;
    private readonly IDiceRandomSource _randomSource;
    private readonly IClock _clock;
    private readonly IIdGenerator _ids;

    public DiceRollerService(
        IDiceRandomSource randomSource,
        IClock clock,
        IIdGenerator ids,
        SafeDiceExpressionEvaluator? evaluator = null)
    {
        _randomSource = randomSource ?? throw new ArgumentNullException(nameof(randomSource));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _ids = ids ?? throw new ArgumentNullException(nameof(ids));
        _evaluator = evaluator ?? new SafeDiceExpressionEvaluator();
    }

    public Result<DiceRollResult> Evaluate(string rawExpression, Guid? actorId = null) =>
        _evaluator.Evaluate(rawExpression, _randomSource, _ids.NewId(), _clock.UtcNow, actorId);
}
