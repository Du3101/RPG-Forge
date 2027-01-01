using System.Globalization;
using System.Text;
using RpgForge.Domain.Common;

namespace RpgForge.Domain.Dice;

public sealed class SafeDiceExpressionEvaluator
{
    public Result<DiceRollResult> Evaluate(
        string? rawExpression,
        IDiceRandomSource randomSource,
        Guid rollId,
        DateTimeOffset timestampUtc,
        Guid? actorId = null)
    {
        ArgumentNullException.ThrowIfNull(randomSource);

        if (string.IsNullOrWhiteSpace(rawExpression))
        {
            return Result<DiceRollResult>.Failure(ErrorCode.DiceExpressionEmpty);
        }

        if (rawExpression.Length > DiceEvaluationLimits.MaxExpressionLength)
        {
            return Result<DiceRollResult>.Failure(ErrorCode.DiceExpressionTooLong);
        }

        var parser = new Parser(rawExpression);
        var parseResult = parser.ParseInput();
        if (!parseResult.IsSuccess)
        {
            return Result<DiceRollResult>.Failure(parseResult.Error!);
        }

        var (ast, normalizedExpr, label) = parseResult.Value;
        var groups = new List<DiceGroupRollResult>();
        var evalResult = EvaluateNode(ast, randomSource, groups);
        if (!evalResult.IsSuccess)
        {
            return Result<DiceRollResult>.Failure(evalResult.Error!);
        }

        var (total, breakdown) = evalResult.Value;
        return Result<DiceRollResult>.Success(new DiceRollResult(
            rollId,
            timestampUtc.ToUniversalTime(),
            actorId,
            rawExpression.Trim(),
            normalizedExpr,
            label,
            groups,
            total,
            breakdown));
    }

    private static Result<(long Value, string Text)> EvaluateNode(
        ExprNode node,
        IDiceRandomSource rng,
        List<DiceGroupRollResult> groups)
    {
        switch (node)
        {
            case IntegerNode n:
                return Result<(long, string)>.Success((n.Value, n.Value.ToString(CultureInfo.InvariantCulture)));

            case DiceNode d:
            {
                var rolls = new List<IndividualDieRoll>(d.Count);
                for (var i = 0; i < d.Count; i++)
                {
                    var val = rng.RollDie(d.Faces);
                    rolls.Add(new IndividualDieRoll(
                        i,
                        val,
                        d.Faces,
                        IsKept: true,
                        IsNaturalMin: val == 1,
                        IsNaturalMax: val == d.Faces));
                }

                if (d.SelectionMode != DiceSelectionMode.None)
                {
                    ApplySelection(rolls, d.SelectionMode, d.SelectionCount);
                }

                long subtotal;
                try
                {
                    subtotal = 0;
                    foreach (var r in rolls)
                    {
                        if (r.IsKept)
                        {
                            subtotal = checked(subtotal + r.Value);
                        }
                    }
                }
                catch (OverflowException)
                {
                    return Result<(long, string)>.Failure(ErrorCode.DiceNumericOverflow);
                }

                var fragment = FormatDiceFragment(d);
                groups.Add(new DiceGroupRollResult(fragment, d.Count, d.Faces, d.SelectionMode, d.SelectionCount, rolls, subtotal));

                var parts = rolls.Select(r => r.IsKept
                    ? r.Value.ToString(CultureInfo.InvariantCulture)
                    : $"~{r.Value}~");
                return Result<(long, string)>.Success((subtotal, $"[{string.Join(", ", parts)}]"));
            }

            case UnaryNode u:
            {
                var inner = EvaluateNode(u.Operand, rng, groups);
                if (!inner.IsSuccess) return inner;
                try
                {
                    var val = u.Operator == '+' ? inner.Value.Value : checked(-inner.Value.Value);
                    var text = u.Operator == '+' ? inner.Value.Text : $"-{inner.Value.Text}";
                    return Result<(long, string)>.Success((val, text));
                }
                catch (OverflowException)
                {
                    return Result<(long, string)>.Failure(ErrorCode.DiceNumericOverflow);
                }
            }

            case BinaryNode b:
            {
                var left = EvaluateNode(b.Left, rng, groups);
                if (!left.IsSuccess) return left;
                var right = EvaluateNode(b.Right, rng, groups);
                if (!right.IsSuccess) return right;

                try
                {
                    long val;
                    switch (b.Operator)
                    {
                        case '+':
                            val = checked(left.Value.Value + right.Value.Value);
                            break;
                        case '-':
                            val = checked(left.Value.Value - right.Value.Value);
                            break;
                        case '*':
                            val = checked(left.Value.Value * right.Value.Value);
                            break;
                        case '/':
                            if (right.Value.Value == 0)
                            {
                                return Result<(long, string)>.Failure(ErrorCode.DiceDivisionByZero);
                            }

                            val = FloorDiv(left.Value.Value, right.Value.Value);
                            break;
                        default:
                            return Result<(long, string)>.Failure(ErrorCode.DiceSyntaxInvalid);
                    }

                    var text = $"{left.Value.Text} {b.Operator} {right.Value.Text}";
                    return Result<(long, string)>.Success((val, text));
                }
                catch (OverflowException)
                {
                    return Result<(long, string)>.Failure(ErrorCode.DiceNumericOverflow);
                }
            }

            case GroupNode g:
            {
                var inner = EvaluateNode(g.Inner, rng, groups);
                if (!inner.IsSuccess) return inner;
                return Result<(long, string)>.Success((inner.Value.Value, $"({inner.Value.Text})"));
            }

            default:
                return Result<(long, string)>.Failure(ErrorCode.DiceSyntaxInvalid);
        }
    }

    private static long FloorDiv(long a, long b)
    {
        var q = checked(a / b);
        var r = a % b;
        if (r != 0 && ((a ^ b) < 0))
        {
            q = checked(q - 1);
        }

        return q;
    }

    private static void ApplySelection(List<IndividualDieRoll> rolls, DiceSelectionMode mode, int k)
    {
        var keptIndices = new HashSet<int>();
        IEnumerable<IndividualDieRoll> ordered;

        switch (mode)
        {
            case DiceSelectionMode.KeepHighest:
                ordered = rolls.OrderByDescending(r => r.Value).ThenBy(r => r.Index);
                foreach (var r in ordered.Take(k)) keptIndices.Add(r.Index);
                break;

            case DiceSelectionMode.KeepLowest:
                ordered = rolls.OrderBy(r => r.Value).ThenBy(r => r.Index);
                foreach (var r in ordered.Take(k)) keptIndices.Add(r.Index);
                break;

            case DiceSelectionMode.DropHighest:
                ordered = rolls.OrderByDescending(r => r.Value).ThenBy(r => r.Index);
                foreach (var r in ordered.Skip(k)) keptIndices.Add(r.Index);
                break;

            case DiceSelectionMode.DropLowest:
                ordered = rolls.OrderBy(r => r.Value).ThenBy(r => r.Index);
                foreach (var r in ordered.Skip(k)) keptIndices.Add(r.Index);
                break;
        }

        for (var i = 0; i < rolls.Count; i++)
        {
            var r = rolls[i];
            var kept = keptIndices.Contains(r.Index);
            if (r.IsKept != kept)
            {
                rolls[i] = r with { IsKept = kept };
            }
        }
    }

    private static string FormatDiceFragment(DiceNode d)
    {
        var sb = new StringBuilder();
        sb.Append(d.Count);
        sb.Append('d');
        sb.Append(d.Faces);
        if (d.SelectionMode != DiceSelectionMode.None)
        {
            var tag = d.SelectionMode switch
            {
                DiceSelectionMode.KeepHighest => "kh",
                DiceSelectionMode.KeepLowest => "kl",
                DiceSelectionMode.DropHighest => "dh",
                DiceSelectionMode.DropLowest => "dl",
                _ => string.Empty
            };
            sb.Append(tag);
            sb.Append(d.SelectionCount);
        }

        return sb.ToString();
    }

    private abstract record ExprNode;
    private sealed record IntegerNode(long Value) : ExprNode;
    private sealed record DiceNode(int Count, int Faces, DiceSelectionMode SelectionMode, int SelectionCount) : ExprNode;
    private sealed record UnaryNode(char Operator, ExprNode Operand) : ExprNode;
    private sealed record BinaryNode(char Operator, ExprNode Left, ExprNode Right) : ExprNode;
    private sealed record GroupNode(ExprNode Inner) : ExprNode;

    private sealed class Parser
    {
        private readonly string _src;
        private int _pos;
        private int _parenDepth;
        private int _totalDice;

        public Parser(string source)
        {
            _src = source;
        }

        public Result<(ExprNode Ast, string NormalizedExpression, string? Label)> ParseInput()
        {
            SkipWs();
            var exprStart = _pos;
            var exprRes = ParseExpression();
            if (!exprRes.IsSuccess)
            {
                return Result<(ExprNode, string, string?)>.Failure(exprRes.Error!);
            }

            var exprEnd = _pos;
            var wsCount = SkipWs();

            string? label = null;
            if (_pos < _src.Length)
            {
                if (wsCount == 0)
                {
                    return Result<(ExprNode, string, string?)>.Failure(ErrorCode.DiceSyntaxInvalid);
                }

                var first = _src[_pos];
                if (!char.IsLetter(first) && first != '#')
                {
                    return Result<(ExprNode, string, string?)>.Failure(ErrorCode.DiceSyntaxInvalid);
                }

                // Disambiguate trailing dice group without operator (e.g. "1d20 d6", "1d20 D%").
                if ((first == 'd' || first == 'D') &&
                    _pos + 1 < _src.Length &&
                    (char.IsAsciiDigit(_src[_pos + 1]) || _src[_pos + 1] == '%'))
                {
                    return Result<(ExprNode, string, string?)>.Failure(ErrorCode.DiceSyntaxInvalid);
                }

                var rawLabel = _src[_pos..];
                foreach (var ch in rawLabel)
                {
                    if (char.IsControl(ch))
                    {
                        return Result<(ExprNode, string, string?)>.Failure(ErrorCode.DiceLabelTooLong);
                    }
                }

                var trimmedLabel = rawLabel.Trim();
                if (trimmedLabel.Length > DiceEvaluationLimits.MaxLabelLength)
                {
                    return Result<(ExprNode, string, string?)>.Failure(ErrorCode.DiceLabelTooLong);
                }

                label = trimmedLabel.Length == 0 ? null : trimmedLabel;
            }

            var normalized = _src[exprStart..exprEnd].Trim();
            return Result<(ExprNode, string, string?)>.Success((exprRes.Value!, normalized, label));
        }

        private Result<ExprNode> ParseExpression()
        {
            var leftRes = ParseTerm();
            if (!leftRes.IsSuccess) return leftRes;
            var node = leftRes.Value!;

            while (true)
            {
                var save = _pos;
                SkipWs();
                if (_pos < _src.Length && (_src[_pos] == '+' || _src[_pos] == '-'))
                {
                    var op = _src[_pos++];
                    SkipWs();
                    var rightRes = ParseTerm();
                    if (!rightRes.IsSuccess) return rightRes;
                    node = new BinaryNode(op, node, rightRes.Value!);
                }
                else
                {
                    _pos = save;
                    break;
                }
            }

            return Result<ExprNode>.Success(node);
        }

        private Result<ExprNode> ParseTerm()
        {
            var leftRes = ParseUnary();
            if (!leftRes.IsSuccess) return leftRes;
            var node = leftRes.Value!;

            while (true)
            {
                var save = _pos;
                SkipWs();
                if (_pos < _src.Length && (_src[_pos] == '*' || _src[_pos] == '/'))
                {
                    var op = _src[_pos++];
                    SkipWs();
                    var rightRes = ParseUnary();
                    if (!rightRes.IsSuccess) return rightRes;
                    node = new BinaryNode(op, node, rightRes.Value!);
                }
                else
                {
                    _pos = save;
                    break;
                }
            }

            return Result<ExprNode>.Success(node);
        }

        private Result<ExprNode> ParseUnary()
        {
            SkipWs();
            if (_pos < _src.Length && (_src[_pos] == '+' || _src[_pos] == '-'))
            {
                var op = _src[_pos++];
                SkipWs();
                var innerRes = ParseUnary();
                if (!innerRes.IsSuccess) return innerRes;
                return Result<ExprNode>.Success(new UnaryNode(op, innerRes.Value!));
            }

            return ParsePrimary();
        }

        private Result<ExprNode> ParsePrimary()
        {
            SkipWs();
            if (_pos >= _src.Length)
            {
                return Result<ExprNode>.Failure(ErrorCode.DiceSyntaxInvalid);
            }

            var ch = _src[_pos];
            if (ch == '(')
            {
                _parenDepth++;
                if (_parenDepth > DiceEvaluationLimits.MaxParenthesisDepth)
                {
                    return Result<ExprNode>.Failure(ErrorCode.DiceParenthesisDepthExceeded);
                }

                _pos++;
                var innerRes = ParseExpression();
                if (!innerRes.IsSuccess) return innerRes;
                SkipWs();
                if (_pos >= _src.Length || _src[_pos] != ')')
                {
                    return Result<ExprNode>.Failure(ErrorCode.DiceSyntaxInvalid);
                }

                _pos++;
                _parenDepth--;
                return Result<ExprNode>.Success(new GroupNode(innerRes.Value!));
            }

            if (ch == 'd' || ch == 'D')
            {
                return ParseDiceTerm(hasExplicitCount: false, countText: null);
            }

            if (char.IsAsciiDigit(ch))
            {
                var digitsStart = _pos;
                while (_pos < _src.Length && char.IsAsciiDigit(_src[_pos]))
                {
                    _pos++;
                }

                var digits = _src[digitsStart.._pos];
                if (_pos < _src.Length && (_src[_pos] == 'd' || _src[_pos] == 'D'))
                {
                    return ParseDiceTerm(hasExplicitCount: true, countText: digits);
                }

                if (!long.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var intVal))
                {
                    return Result<ExprNode>.Failure(ErrorCode.DiceNumericOverflow);
                }

                return Result<ExprNode>.Success(new IntegerNode(intVal));
            }

            return Result<ExprNode>.Failure(ErrorCode.DiceSyntaxInvalid);
        }

        private Result<ExprNode> ParseDiceTerm(bool hasExplicitCount, string? countText)
        {
            int count;
            if (!hasExplicitCount)
            {
                count = 1;
            }
            else
            {
                if (!int.TryParse(countText, NumberStyles.None, CultureInfo.InvariantCulture, out count) ||
                    count < DiceEvaluationLimits.MinDicePerGroup ||
                    count > DiceEvaluationLimits.MaxDicePerGroup)
                {
                    return Result<ExprNode>.Failure(ErrorCode.DiceCountOutOfRange);
                }
            }

            // Consume 'd' or 'D'
            _pos++;
            if (_pos >= _src.Length)
            {
                return Result<ExprNode>.Failure(ErrorCode.DiceSyntaxInvalid);
            }

            int faces;
            if (_src[_pos] == '%')
            {
                _pos++;
                faces = 100;
            }
            else if (char.IsAsciiDigit(_src[_pos]))
            {
                var facesStart = _pos;
                while (_pos < _src.Length && char.IsAsciiDigit(_src[_pos]))
                {
                    _pos++;
                }

                var facesText = _src[facesStart.._pos];
                if (!int.TryParse(facesText, NumberStyles.None, CultureInfo.InvariantCulture, out faces) ||
                    faces < DiceEvaluationLimits.MinFaces ||
                    faces > DiceEvaluationLimits.MaxFaces)
                {
                    return Result<ExprNode>.Failure(ErrorCode.DiceFacesOutOfRange);
                }
            }
            else
            {
                return Result<ExprNode>.Failure(ErrorCode.DiceSyntaxInvalid);
            }

            _totalDice += count;
            if (_totalDice > DiceEvaluationLimits.MaxTotalDicePerExpression)
            {
                return Result<ExprNode>.Failure(ErrorCode.DiceTotalCountExceeded);
            }

            var selectionMode = DiceSelectionMode.None;
            var selectionCount = 0;

            if (_pos + 1 < _src.Length)
            {
                var c0 = char.ToLowerInvariant(_src[_pos]);
                var c1 = char.ToLowerInvariant(_src[_pos + 1]);
                if (c0 == 'k' && c1 == 'h') selectionMode = DiceSelectionMode.KeepHighest;
                else if (c0 == 'k' && c1 == 'l') selectionMode = DiceSelectionMode.KeepLowest;
                else if (c0 == 'd' && c1 == 'h') selectionMode = DiceSelectionMode.DropHighest;
                else if (c0 == 'd' && c1 == 'l') selectionMode = DiceSelectionMode.DropLowest;

                if (selectionMode != DiceSelectionMode.None)
                {
                    _pos += 2;
                    if (_pos < _src.Length && char.IsAsciiDigit(_src[_pos]))
                    {
                        var kStart = _pos;
                        while (_pos < _src.Length && char.IsAsciiDigit(_src[_pos]))
                        {
                            _pos++;
                        }

                        var kText = _src[kStart.._pos];
                        if (!int.TryParse(kText, NumberStyles.None, CultureInfo.InvariantCulture, out selectionCount))
                        {
                            return Result<ExprNode>.Failure(ErrorCode.DiceSelectionInvalid);
                        }
                    }
                    else
                    {
                        selectionCount = 1;
                    }

                    var valid = selectionMode is DiceSelectionMode.KeepHighest or DiceSelectionMode.KeepLowest
                        ? selectionCount >= 1 && selectionCount <= count
                        : selectionCount >= 1 && selectionCount < count;

                    if (!valid)
                    {
                        return Result<ExprNode>.Failure(ErrorCode.DiceSelectionInvalid);
                    }
                }
            }

            return Result<ExprNode>.Success(new DiceNode(count, faces, selectionMode, selectionCount));
        }

        private int SkipWs()
        {
            var start = _pos;
            while (_pos < _src.Length && (_src[_pos] == ' ' || _src[_pos] == '\t'))
            {
                _pos++;
            }

            return _pos - start;
        }
    }
}
