namespace VISUALLabAI.Domain.Ai;

/// <summary>AI_PROVIDER (SRS §8.1, GW-19). Any OpenAI-compatible endpoint.</summary>
public class AiProvider
{
    public int AiProviderId { get; set; }
    public required string Name { get; set; }

    /// <summary>Display only: every provider is called through its OpenAI-compatible endpoint.</summary>
    public string ApiStyle { get; set; } = "OpenAI-compatible";

    public required string BaseUrl { get; set; }

    /// <summary>
    /// Configuration key that holds the API key (user secrets / environment variable), e.g. "AiKeys:Groq".
    /// The key itself is never stored in the database or sent to a browser (GW-16).
    /// </summary>
    public string? ApiKeySecretRef { get; set; }

    /// <summary>Lower is tried first (GW-02).</summary>
    public int Priority { get; set; }

    /// <summary>IANA time zone whose midnight resets the provider's daily limits (GW-04), e.g. "America/Los_Angeles".</summary>
    public string ResetTimeZone { get; set; } = "UTC";

    /// <summary>A lab-server model (e.g. Ollama). Needs no key and is used only when "Use lab server" is on (GW-11).</summary>
    public bool IsLocal { get; set; }

    public bool IsEnabled { get; set; } = true;

    public List<AiModel> Models { get; set; } = [];
}
