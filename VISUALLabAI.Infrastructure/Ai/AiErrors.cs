using System.ClientModel;
using VISUALLabAI.Domain.Ai;

namespace VISUALLabAI.Infrastructure.Ai;

/// <summary>Turns provider exceptions (OpenAI SDK or plain HTTP) into gateway decisions.</summary>
public static class AiErrors
{
    /// <summary>The HTTP status the provider answered with, or null if it was never reached.</summary>
    public static int? HttpStatus(Exception ex) => ex switch
    {
        ClientResultException { Status: > 0 } c => c.Status,
        HttpRequestException { StatusCode: { } code } => (int)code,
        _ => ex.InnerException is null ? null : HttpStatus(ex.InnerException),
    };

    public static string Classify(Exception ex) => HttpStatus(ex) switch
    {
        429 when IsDailyLimit(ex.Message) => AiLogStatus.DailyLimit,
        429 => AiLogStatus.RateLimited,
        401 or 403 => AiLogStatus.AuthFailed,
        >= 500 => AiLogStatus.ServerError,
        > 0 => AiLogStatus.Error,
        // Never got an HTTP answer: DNS, refused connection, TLS, or our timeout.
        _ => ex is ClientResultException or HttpRequestException or OperationCanceledException or TimeoutException
             || ex.InnerException is HttpRequestException
            ? AiLogStatus.Unreachable
            : AiLogStatus.Error,
    };

    /// <summary>Gemini ("…PerDay…"), Groq ("requests per day (RPD)") and OpenRouter ("free-models-per-day") all say so.</summary>
    public static bool IsDailyLimit(string message)
    {
        var m = message.ToLowerInvariant();
        return m.Contains("per day") || m.Contains("perday") || m.Contains("per-day") || m.Contains("daily") || m.Contains("rpd");
    }

    public static TimeSpan? RetryAfter(Exception ex)
    {
        var raw = (ex as ClientResultException)?.GetRawResponse();
        if (raw is not null && raw.Headers.TryGetValue("retry-after", out var value) && double.TryParse(value, out var secs) && secs > 0)
            return TimeSpan.FromSeconds(Math.Min(secs, 3600));
        return null;
    }
}
