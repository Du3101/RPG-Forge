using RpgForge.Domain.Common;
using RpgForge.Domain.Dice;
using Xunit;

namespace RpgForge.Domain.Tests;

public sealed class DiceExpressionEvaluatorTests
{
    private readonly SafeDiceExpressionEvaluator _evaluator = new();
    private static readonly DateTimeOffset Now = new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private sealed class SequenceRandomSource(params int[] values) : IDiceRandomSource
    {
        private int _index;

        public int RollDie(int faces)
        {
            if (_index >= values.Length)
            {
                return 1;
            }

            return values[_index++];
        }
    }

    [Theory]
    [InlineData("d20", new[] { 14 }, 14, "d20", null)]
    [InlineData("1D20 + 5 Percepção", new[] { 12 }, 17, "1D20 + 5", "Percepção")]
    [InlineData("3d10 + 2d4 + 5", new[] { 3, 7, 10, 1, 4 }, 30, "3d10 + 2d4 + 5", null)]
    [InlineData("1d%", new[] { 87 }, 87, "1d%", null)]
    [InlineData("d%", new[] { 100 }, 100, "d%", null)]
    [InlineData("2 + 3 * 4", new int[0], 14, "2 + 3 * 4", null)]
    [InlineData("(2d6 + 4) / 2 Metade", new[] { 3, 4 }, 5, "(2d6 + 4) / 2", "Metade")]
    [InlineData("1d20 Dano", new[] { 9 }, 9, "1d20", "Dano")]
    [InlineData("1d20 #ataque-1", new[] { 15 }, 15, "1d20", "#ataque-1")]
    [InlineData("2d20kh1 + 3 Investigação oculta", new[] { 4, 18 }, 21, "2d20kh1 + 3", "Investigação oculta")]
    [InlineData("2d20KH + 2", new[] { 17, 5 }, 19, "2d20KH + 2", null)]
    [InlineData("2d20kl1", new[] { 19, 3 }, 3, "2d20kl1", null)]
    [InlineData("4d6kh3", new[] { 2, 6, 4, 5 }, 15, "4d6kh3", null)]
    [InlineData("4d6dl1", new[] { 5, 1, 4, 3 }, 12, "4d6dl1", null)]
    [InlineData("4d6dh1", new[] { 6, 2, 3, 4 }, 9, "4d6dh1", null)]
    [InlineData("-5 / 2", new int[0], -3, "-5 / 2", null)]
    [InlineData("5 / 2", new int[0], 2, "5 / 2", null)]
    [InlineData("7 / 2", new int[0], 3, "7 / 2", null)]
    [InlineData("(-2d6) / 2", new[] { 2, 3 }, -3, "(-2d6) / 2", null)]
    [InlineData("+4 + -2", new int[0], 2, "+4 + -2", null)]
    public void Evaluate_ValidExpressions_ReturnsExpectedTotalsAndLabels(
        string expr,
        int[] rolls,
        long expectedTotal,
        string expectedNormalized,
        string? expectedLabel)
    {
        var rng = new SequenceRandomSource(rolls);
        var res = _evaluator.Evaluate(expr, rng, Guid.NewGuid(), Now);

        Assert.True(res.IsSuccess, res.Error?.Code.ToString());
        Assert.Equal(expectedTotal, res.Value!.Total);
        Assert.Equal(expectedNormalized, res.Value.NormalizedExpression);
        Assert.Equal(expectedLabel, res.Value.Label);
    }

    [Fact]
    public void Evaluate_KeepDropTieBreakingAndNaturalFlags_AreDeterministic()
    {
        var rng = new SequenceRandomSource(20, 20, 1);
        var res = _evaluator.Evaluate("3d20kh2", rng, Guid.NewGuid(), Now);

        Assert.True(res.IsSuccess);
        var group = Assert.Single(res.Value!.Groups);
        Assert.Equal(3, group.Rolls.Count);
        Assert.True(group.Rolls[0].IsKept);
        Assert.True(group.Rolls[0].IsNaturalMax);
        Assert.True(group.Rolls[1].IsKept);
        Assert.True(group.Rolls[1].IsNaturalMax);
        Assert.False(group.Rolls[2].IsKept);
        Assert.True(group.Rolls[2].IsNaturalMin);
        Assert.Equal(40, res.Value.Total);
    }

    [Fact]
    public void Evaluate_KeepLowestTieBreaking_PicksEarlierIndexFirst()
    {
        var rng = new SequenceRandomSource(4, 4, 1);
        var res = _evaluator.Evaluate("3d6kl2", rng, Guid.NewGuid(), Now);

        Assert.True(res.IsSuccess);
        var rolls = res.Value!.Groups[0].Rolls;
        Assert.True(rolls[0].IsKept);   // value 4, index 0
        Assert.False(rolls[1].IsKept);  // value 4, index 1
        Assert.True(rolls[2].IsKept);   // value 1, index 2
        Assert.Equal(5, res.Value.Total);
    }

    [Theory]
    [InlineData("", ErrorCode.DiceExpressionEmpty)]
    [InlineData("   \t  ", ErrorCode.DiceExpressionEmpty)]
    [InlineData("10 / 0", ErrorCode.DiceDivisionByZero)]
    [InlineData("1d20 / (2 - 2)", ErrorCode.DiceDivisionByZero)]
    [InlineData("101d6", ErrorCode.DiceCountOutOfRange)]
    [InlineData("0d6", ErrorCode.DiceCountOutOfRange)]
    [InlineData("999999999999999999d6", ErrorCode.DiceCountOutOfRange)]
    [InlineData("1d1", ErrorCode.DiceFacesOutOfRange)]
    [InlineData("1d1001", ErrorCode.DiceFacesOutOfRange)]
    [InlineData("1d99999999999999999", ErrorCode.DiceFacesOutOfRange)]
    [InlineData("100d6 + 100d6 + 1d6", ErrorCode.DiceTotalCountExceeded)]
    [InlineData("2d20kh3", ErrorCode.DiceSelectionInvalid)]
    [InlineData("2d20kh0", ErrorCode.DiceSelectionInvalid)]
    [InlineData("2d20dh2", ErrorCode.DiceSelectionInvalid)]
    [InlineData("1d20dl1", ErrorCode.DiceSelectionInvalid)]
    [InlineData("2d20kl99999999999999", ErrorCode.DiceSelectionInvalid)]
    [InlineData("1d20 + Dano", ErrorCode.DiceSyntaxInvalid)]
    [InlineData("1d20 5", ErrorCode.DiceSyntaxInvalid)]
    [InlineData("1d20 d6", ErrorCode.DiceSyntaxInvalid)]
    [InlineData("1d20 D%", ErrorCode.DiceSyntaxInvalid)]
    [InlineData("eval(1+1)", ErrorCode.DiceSyntaxInvalid)]
    [InlineData("1d20; rm -rf", ErrorCode.DiceSyntaxInvalid)]
    [InlineData("(1d20 + 2", ErrorCode.DiceSyntaxInvalid)]
    [InlineData("1d20abc", ErrorCode.DiceSyntaxInvalid)]
    [InlineData("999999999999999999999999999999", ErrorCode.DiceNumericOverflow)]
    public void Evaluate_InvalidOrMaliciousExpressions_FailWithExpectedErrorCode(string expr, ErrorCode expectedError)
    {
        var rng = new SequenceRandomSource(10);
        var res = _evaluator.Evaluate(expr, rng, Guid.NewGuid(), Now);

        Assert.False(res.IsSuccess);
        Assert.Equal(expectedError, res.Error!.Code);
    }

    [Fact]
    public void Evaluate_ExpressionTooLong_ReturnsDiceExpressionTooLong()
    {
        var expr = "1d20" + new string(' ', DiceEvaluationLimits.MaxExpressionLength);
        var res = _evaluator.Evaluate(expr, new SequenceRandomSource(10), Guid.NewGuid(), Now);

        Assert.False(res.IsSuccess);
        Assert.Equal(ErrorCode.DiceExpressionTooLong, res.Error!.Code);
    }

    [Fact]
    public void Evaluate_ParenthesisDepthExceeded_ReturnsError()
    {
        var expr = new string('(', 17) + "1d6" + new string(')', 17);
        var res = _evaluator.Evaluate(expr, new SequenceRandomSource(3), Guid.NewGuid(), Now);

        Assert.False(res.IsSuccess);
        Assert.Equal(ErrorCode.DiceParenthesisDepthExceeded, res.Error!.Code);
    }

    [Fact]
    public void Evaluate_LabelTooLongOrControlChar_ReturnsDiceLabelTooLong()
    {
        var longLabel = "1d20 " + new string('a', DiceEvaluationLimits.MaxLabelLength + 1);
        var resLong = _evaluator.Evaluate(longLabel, new SequenceRandomSource(10), Guid.NewGuid(), Now);
        Assert.False(resLong.IsSuccess);
        Assert.Equal(ErrorCode.DiceLabelTooLong, resLong.Error!.Code);

        var ctrlLabel = "1d20 teste\ninjecao";
        var resCtrl = _evaluator.Evaluate(ctrlLabel, new SequenceRandomSource(10), Guid.NewGuid(), Now);
        Assert.False(resCtrl.IsSuccess);
        Assert.Equal(ErrorCode.DiceLabelTooLong, resCtrl.Error!.Code);
    }

    [Fact]
    public void Evaluate_MultiplicationOverflow_ReturnsDiceNumericOverflow()
    {
        var expr = "9223372036854775807 * 2";
        var res = _evaluator.Evaluate(expr, new SequenceRandomSource(), Guid.NewGuid(), Now);

        Assert.False(res.IsSuccess);
        Assert.Equal(ErrorCode.DiceNumericOverflow, res.Error!.Code);
    }
}
