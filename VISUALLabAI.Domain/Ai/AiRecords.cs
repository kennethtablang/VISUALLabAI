namespace VISUALLabAI.Domain.Ai;

/// <summary>AI_RESPONSE_CACHE (GW-05). CacheKey = SHA-256(template key + version + normalized input + level + language).</summary>
public class AiResponseCache
{
    public long AiResponseCacheId { get; set; }
    public required string CacheKey { get; set; }
    public int AiPromptTemplateId { get; set; }
    public string? TopicKey { get; set; }
    public required string ResponseText { get; set; }

    /// <summary>Who produced it, shown as "cached · Groq llama-3.3-70b" (AI-11).</summary>
    public required string ProviderName { get; set; }
    public required string ModelKey { get; set; }

    public int HitCount { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ExpiresAt { get; set; }
}

/// <summary>
/// AI_REQUEST_LOG (GW-15): one row per provider attempt, plus one row for a cache hit.
/// Attempts of one user request share <see cref="RequestId"/>. Provider/model names are copied so history
/// survives edits to the registry.
/// </summary>
public class AiRequestLog
{
    public long AiRequestLogId { get; set; }
    public Guid RequestId { get; set; }
    public required string UserPseudoId { get; set; }
    public AiFeature Feature { get; set; }
    public string? TemplateKey { get; set; }
    public int? TemplateVersion { get; set; }
    public string? TopicKey { get; set; }
    public int? AiModelId { get; set; }
    public string? ProviderName { get; set; }
    public string? ModelKey { get; set; }
    public bool WasFallback { get; set; }
    public int PromptTokens { get; set; }
    public int CompletionTokens { get; set; }
    public int LatencyMs { get; set; }
    public bool CacheHit { get; set; }
    public required string Status { get; set; }
    public string? Error { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>AI_USER_QUOTA: composite key (UserId, QuotaDate); incremented atomically (DR-03).</summary>
public class AiUserQuota
{
    public int UserId { get; set; }
    public DateOnly QuotaDate { get; set; }
    public int RequestsUsed { get; set; }
}

/// <summary>AI_FEEDBACK: 👍/👎 on an answer (AI-R5).</summary>
public class AiFeedback
{
    public long AiFeedbackId { get; set; }
    public long AiResponseCacheId { get; set; }
    public int UserId { get; set; }
    public bool IsHelpful { get; set; }
    public string? Comment { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
