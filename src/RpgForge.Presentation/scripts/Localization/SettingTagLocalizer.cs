namespace RpgForge.Presentation.Localization;

public static class SettingTagLocalizer
{
    public static string TranslateTag(string tag, Func<string, string> tr)
    {
        var trimmed = (tag ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return string.Empty;
        }

        var key = $"tag.{trimmed.ToLowerInvariant()}";
        var translated = tr(key);
        return string.Equals(translated, key, StringComparison.Ordinal) ? trimmed : translated;
    }

    public static string FormatTags(IEnumerable<string> tags, Func<string, string> tr, string separator = " · ") =>
        string.Join(
            separator,
            tags
                .Select(t => TranslateTag(t, tr))
                .Where(t => t.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase));
}
