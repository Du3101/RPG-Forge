using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using RpgForge.Domain.Common;

namespace RpgForge.Domain.Characters;

public sealed record HexColor
{
    private static readonly Regex HexRegex = new(@"^#[0-9A-Fa-f]{6}$", RegexOptions.Compiled);

    public string Value { get; }

    [JsonConstructor]
    private HexColor(string value)
    {
        Value = value;
    }

    public static Result<HexColor> Create(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return Result<HexColor>.Failure(ErrorCode.InvalidColorFormat);
        }

        var trimmed = raw.Trim();
        if (!HexRegex.IsMatch(trimmed))
        {
            return Result<HexColor>.Failure(ErrorCode.InvalidColorFormat);
        }

        return Result<HexColor>.Success(new HexColor(trimmed.ToUpperInvariant()));
    }

    public static HexColor FromKnown(string hex)
    {
        var result = Create(hex);
        if (!result.IsSuccess)
        {
            throw new ArgumentException($"Invalid canonical hex color: {hex}", nameof(hex));
        }

        return result.Value!;
    }

    public override string ToString() => Value;
}
