using System.Text.RegularExpressions;

namespace VISUALLabAI.Application.Ai;

/// <summary>Masks obvious personal data in free text before it leaves the server (GW-P2).</summary>
public static partial class PiiMasker
{
    [GeneratedRegex(@"[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}")]
    private static partial Regex Email();

    // PH mobile/landline (+63 917 123 4567, 0917-123-4567, (02) 8123 4567) and other long phone-like runs.
    [GeneratedRegex(@"(\+?63[\s\-]?|\b0)9\d{2}[\s\-]?\d{3}[\s\-]?\d{4}\b|\(0\d{1,2}\)\s?\d{3,4}[\s\-]?\d{4}\b")]
    private static partial Regex Phone();

    // Student numbers such as 2026-00123, 20-12345, 2021-1-00123.
    [GeneratedRegex(@"\b(19|20)?\d{2}-(\d-)?\d{4,6}\b")]
    private static partial Regex StudentNo();

    public static string Mask(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        text = Email().Replace(text, "[email]");
        text = Phone().Replace(text, "[phone]");
        text = StudentNo().Replace(text, "[id]");
        return text;
    }
}
