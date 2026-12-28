using System.Text.RegularExpressions;

namespace CadenceStudy.Api.Infrastructure.Security;

/// <summary>
/// Sanitizes plain-text fields (user input or AI output) by stripping script/style blocks,
/// HTML tags, and unsafe control characters, then trimming to the configured max length.
/// </summary>
public static partial class TextSanitizer
{
    [GeneratedRegex(@"<(script|style)\b[^>]*>.*?</\1>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex ScriptOrStyleTagRegex();

    [GeneratedRegex(@"<[^>]+>", RegexOptions.Singleline)]
    private static partial Regex HtmlTagRegex();

    public static string SanitizePlainText(string? input, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(input) || maxLength <= 0)
        {
            return string.Empty;
        }

        var withoutBlocks = ScriptOrStyleTagRegex().Replace(input, string.Empty);
        var withoutTags = HtmlTagRegex().Replace(withoutBlocks, string.Empty);

        var cleaned = new string(withoutTags
            .Where(ch => !char.IsControl(ch) || ch is '\n' or '\r' or '\t')
            .ToArray())
            .Trim();

        return cleaned.Length <= maxLength ? cleaned : cleaned[..maxLength].TrimEnd();
    }

    public static string SanitizeSingleLine(string? input, int maxLength)
    {
        var text = SanitizePlainText(input, maxLength * 2);
        if (text.Length == 0)
        {
            return string.Empty;
        }

        var collapsed = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return collapsed.Length <= maxLength ? collapsed : collapsed[..maxLength].TrimEnd();
    }
}
