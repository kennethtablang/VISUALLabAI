using System.Security.Cryptography;
using System.Text;

namespace VISUALLabAI.Application.Classes;

/// <summary>Join codes like "K7M-Q2P": easy to read aloud and type, with no 0/O or 1/I/L to confuse.</summary>
public static class JoinCode
{
    public const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
    public const int Length = 6;

    /// <summary>Stored form: 6 characters, no dash.</summary>
    public static string Generate()
    {
        Span<char> chars = stackalloc char[Length];
        for (var i = 0; i < Length; i++)
            chars[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        return new string(chars);
    }

    /// <summary>Accepts what students type ("k7m q2p", "K7M-Q2P") and returns the stored form, or null if malformed.</summary>
    public static string? Normalize(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return null;
        var sb = new StringBuilder(Length);
        foreach (var ch in input.ToUpperInvariant())
        {
            if (ch is ' ' or '-') continue;
            if (!Alphabet.Contains(ch)) return null;
            sb.Append(ch);
        }
        return sb.Length == Length ? sb.ToString() : null;
    }

    /// <summary>Display form with a dash in the middle: "K7MQ2P" → "K7M-Q2P".</summary>
    public static string Format(string stored) =>
        stored.Length == Length ? $"{stored[..3]}-{stored[3..]}" : stored;
}
