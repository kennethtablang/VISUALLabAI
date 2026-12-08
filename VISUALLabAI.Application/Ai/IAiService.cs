using VISUALLabAI.Domain.Ai;

namespace VISUALLabAI.Application.Ai;

/// <summary>
/// The AI Gateway (SRS §5.2, §9.4): the only way any part of the system talks to an AI provider.
/// Handles routing, fallback, rate limits, caching, quotas and logging.
/// </summary>
public interface IAiService
{
    Task<AiOutcome> CompleteAsync(AiRequest request, CancellationToken ct);

    /// <summary>Streams text deltas (GW-13); the last chunk carries the final outcome.</summary>
    IAsyncEnumerable<AiStreamChunk> StreamAsync(AiRequest request, CancellationToken ct);
}

public sealed record AiRequest
{
    public required AiFeature Feature { get; init; }
    public required string TemplateKey { get; init; }

    /// <summary>Values for the template's {{placeholders}}. Must never contain PII (GW-P1).</summary>
    public required IReadOnlyDictionary<string, string> Variables { get; init; }

    /// <summary>Identifies "the same question" for the cache (GW-05): e.g. topic + input hash + step (+ question).</summary>
    public required string CacheDiscriminator { get; init; }

    public string Level { get; init; } = "Standard";
    public string Language { get; init; } = "English";
    public string? TopicKey { get; init; }

    public required int UserId { get; init; }

    /// <summary>Instructors and administrators have no daily student quota (GW-07 applies to students).</summary>
    public bool QuotaExempt { get; init; }

    /// <summary>The user's model choice (AI-11), honoured when allowed (GW-18).</summary>
    public int? PreferredModelId { get; init; }
}

public sealed record AiResult(
    string Text,
    string ProviderName,
    string ModelKey,
    bool FromCache,
    bool WasFallback,
    int? QuotaRemaining,
    long? CacheId);

public enum AiFailure
{
    None,
    /// <summary>No provider is reachable or configured (GW-10).</summary>
    Unavailable,
    /// <summary>Every provider is throttled right now (GW-09).</summary>
    Busy,
    /// <summary>The student used today's requests (GW-07).</summary>
    QuotaExceeded,
}

public sealed record AiOutcome(AiResult? Result, AiFailure Failure, string? Message, int? RetryAfterSeconds = null)
{
    public static AiOutcome Ok(AiResult r) => new(r, AiFailure.None, null);
    public static AiOutcome Fail(AiFailure f, string message, int? retryAfter = null) => new(null, f, message, retryAfter);
}

/// <summary>A streamed text delta, or (last) the final outcome.</summary>
public sealed record AiStreamChunk(string? Delta, AiOutcome? Final);
