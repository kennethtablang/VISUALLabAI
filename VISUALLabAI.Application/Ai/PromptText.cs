using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace VISUALLabAI.Application.Ai;

/// <summary>Prompt rendering, user-input fencing and cache keys.</summary>
public static partial class PromptText
{
    [GeneratedRegex(@"\{\{\s*([A-Za-z0-9_]+)\s*\}\}")]
    private static partial Regex Placeholder();

    [GeneratedRegex(@"</?\s*(USER_INPUT|STATE|PREVIOUS_STATE)\s*>", RegexOptions.IgnoreCase)]
    private static partial Regex Fence();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"<\s*(script|style|iframe)[^>]*>.*?<\s*/\s*\1\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex DangerousBlock();

    [GeneratedRegex(@"</?[A-Za-z][A-Za-z0-9\-]*(\s[^<>]*)?/?>")]
    private static partial Regex HtmlTag();

    /// <summary>Replaces {{name}} with its value; unknown names become empty.</summary>
    public static string Render(string template, IReadOnlyDictionary<string, string> values) =>
        Placeholder().Replace(template, m => values.TryGetValue(m.Groups[1].Value, out var v) ? v : "");

    /// <summary>
    /// Prepares student text for a prompt (GW-P2, GW-P4): masks PII, strips our delimiter tags so the text
    /// can't close its own block, and limits its length.
    /// </summary>
    public static string FenceUserInput(string text, int maxLength = 500)
    {
        text = PiiMasker.Mask(text ?? "");
        text = Fence().Replace(text, "");
        text = text.Trim();
        return text.Length <= maxLength ? text : text[..maxLength];
    }

    /// <summary>
    /// Output filter (GW-P5, AI-R6): AI text is shown as Markdown only, so HTML is removed here and the client
    /// renders Markdown without ever injecting HTML.
    /// </summary>
    public static string CleanOutput(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        text = DangerousBlock().Replace(text, "");
        text = HtmlTag().Replace(text, "");
        return text.Trim();
    }

    /// <summary>"Why didn't  7 move??" and "why didn't 7 move" are the same question for the cache.</summary>
    public static string NormalizeQuestion(string text) =>
        Spaces().Replace(text.Trim().ToLowerInvariant(), " ").TrimEnd('?', '!', '.', ' ');

    /// <summary>GW-05: SHA-256(templateKey + templateVersion + normalizedInput + level + language), 64 hex chars.</summary>
    public static string CacheKey(string templateKey, int version, string normalizedInput, string level, string language)
    {
        var raw = string.Join('\u001F', templateKey, version, normalizedInput, level, language);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));
    }
}
