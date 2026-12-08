namespace VISUALLabAI.Domain.Ai;

/// <summary>AI_MODEL (SRS §8.1, GW-19). Unique on (AiProviderId, ModelKey) (DR-07).</summary>
public class AiModel
{
    public int AiModelId { get; set; }
    public int AiProviderId { get; set; }
    public AiProvider? Provider { get; set; }

    /// <summary>The provider's model id, sent as-is, e.g. "llama-3.3-70b-versatile".</summary>
    public required string ModelKey { get; set; }
    public required string DisplayName { get; set; }

    public AiFeature FeatureRoles { get; set; } = AiFeature.Chat | AiFeature.Narration;

    /// <summary>Requests per minute this model may receive (GW-03). Read at runtime, never hard-coded (C-03).</summary>
    public int RpmLimit { get; set; } = 10;

    /// <summary>Requests per provider day; null = no daily cap (e.g. a lab server).</summary>
    public int? RpdLimit { get; set; }

    /// <summary>Upper bound on max_tokens for this model (GW-12).</summary>
    public int MaxOutputTokens { get; set; } = 600;

    public bool IsEnabled { get; set; } = true;

    /// <summary>Listed in the students' model picker (AI-11) when the admin allows choosing (GW-18).</summary>
    public bool StudentSelectable { get; set; } = true;

    /// <summary>Order within the provider.</summary>
    public int SortOrder { get; set; }
}
