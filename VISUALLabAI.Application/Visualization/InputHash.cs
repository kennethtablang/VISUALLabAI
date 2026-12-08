using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace VISUALLabAI.Application.Visualization;

public static class InputHash
{
    /// <summary>Short, stable hash of the generator input (used for caching and share links).</summary>
    public static string Of(string topicKey, JsonElement input)
    {
        var canonical = topicKey + "|" + JsonSerializer.Serialize(input);
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
        return Convert.ToHexStringLower(bytes)[..16];
    }
}
