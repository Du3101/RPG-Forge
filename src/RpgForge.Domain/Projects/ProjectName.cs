using System.Globalization;
using System.Text;
using RpgForge.Domain.Common;

namespace RpgForge.Domain.Projects;

public sealed record ProjectName
{
    public const int MaxLength = 80;

    private static readonly char[] InvalidChars = ['<', '>', ':', '"', '/', '\\', '|', '?', '*'];

    private static readonly HashSet<string> ReservedWindowsNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
    };

    public string Value { get; }

    private ProjectName(string value)
    {
        Value = value;
    }

    public static Result<ProjectName> Create(string? rawName)
    {
        if (string.IsNullOrWhiteSpace(rawName))
        {
            return Result<ProjectName>.Failure(ErrorCode.ProjectNameEmpty);
        }

        var trimmed = rawName.Trim();
        if (trimmed.Length > MaxLength)
        {
            return Result<ProjectName>.Failure(ErrorCode.ProjectNameTooLong);
        }

        if (trimmed.EndsWith('.') || trimmed.EndsWith(' '))
        {
            return Result<ProjectName>.Failure(ErrorCode.ProjectNameInvalidChars);
        }

        foreach (var ch in trimmed)
        {
            if (ch <= 0x1F || InvalidChars.Contains(ch))
            {
                return Result<ProjectName>.Failure(ErrorCode.ProjectNameInvalidChars);
            }
        }

        var baseName = trimmed.Split('.')[0].Trim();
        if (ReservedWindowsNames.Contains(trimmed) || ReservedWindowsNames.Contains(baseName))
        {
            return Result<ProjectName>.Failure(ErrorCode.ProjectNameInvalidChars);
        }

        return Result<ProjectName>.Success(new ProjectName(trimmed));
    }

    public string ToFolderName()
    {
        var normalized = Value.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(normalized.Length);
        var lastWasSeparator = false;

        foreach (var ch in normalized)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(ch);
            if (category == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (char.IsAsciiLetterOrDigit(ch))
            {
                builder.Append(char.ToLowerInvariant(ch));
                lastWasSeparator = false;
            }
            else if (ch is ' ' or '-' or '_' or '.')
            {
                if (!lastWasSeparator && builder.Length > 0)
                {
                    builder.Append('-');
                    lastWasSeparator = true;
                }
            }
        }

        var slug = builder.ToString().Trim('-');
        if (string.IsNullOrEmpty(slug) || ReservedWindowsNames.Contains(slug))
        {
            return "rpg-forge-project";
        }

        return slug.Length > MaxLength ? slug[..MaxLength].TrimEnd('-') : slug;
    }

    public override string ToString() => Value;
}
