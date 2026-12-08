using System.ClientModel;
using System.ClientModel.Primitives;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using OpenAI;
using OpenAI.Chat;
using VISUALLabAI.Domain.Ai;

namespace VISUALLabAI.Infrastructure.Ai;

/// <summary>Creates the <see cref="IChatClient"/> for one provider model (GW-01). Replaced by a fake in tests.</summary>
public interface IChatClientFactory
{
    IChatClient Create(AiProvider provider, AiModel model, string? apiKey);
}

/// <summary>
/// Every supported provider (Gemini, Groq, OpenRouter, Ollama, …) exposes an OpenAI-compatible endpoint,
/// so one client type covers them all; a new provider is a database row, not code (GW-19).
/// </summary>
public sealed class OpenAiCompatibleChatClientFactory : IChatClientFactory
{
    public IChatClient Create(AiProvider provider, AiModel model, string? apiKey)
    {
        var options = new OpenAIClientOptions
        {
            Endpoint = new Uri(provider.BaseUrl),
            // The gateway does its own fallback. SDK retries would burn free quota on 429s (GW-04;
            // OpenRouter counts failed attempts against the daily cap).
            RetryPolicy = new ClientRetryPolicy(maxRetries: 0),
            NetworkTimeout = TimeSpan.FromSeconds(45),
            UserAgentApplicationId = "VisuaLabAI",
        };
        // Lab servers (Ollama) ignore the key, but the SDK requires one.
        var credential = new ApiKeyCredential(string.IsNullOrWhiteSpace(apiKey) ? "local" : apiKey);
        return new ChatClient(model.ModelKey, credential, options).AsIChatClient();
    }
}

/// <summary>
/// Reads API keys from configuration (user secrets, environment variables or a vault provider), by the
/// reference stored on the provider row. Keys never reach the database or a browser (GW-16).
/// </summary>
public sealed class AiKeyResolver(IConfiguration config)
{
    /// <summary>Only keys under this section may be referenced, so a provider row can't point at other secrets.</summary>
    public const string Section = "AiKeys";

    public string? Get(AiProvider p) =>
        IsAllowedRef(p.ApiKeySecretRef) ? NullIfBlank(config[p.ApiKeySecretRef!]) : null;

    public bool IsConfigured(AiProvider p) => p.IsLocal || Get(p) is not null;

    public static bool IsAllowedRef(string? reference) =>
        !string.IsNullOrWhiteSpace(reference)
        && reference.StartsWith(Section + ":", StringComparison.OrdinalIgnoreCase)
        && reference.Length > Section.Length + 1
        && reference.All(c => char.IsAsciiLetterOrDigit(c) || c is ':' or '_' or '-' or '.');

    private static string? NullIfBlank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s;
}
