namespace VISUALLabAI.Infrastructure.Ai;

/// <summary>Last known health of a provider, from real requests and "Test connection".</summary>
public sealed record ProviderHealth(DateTime? LastOkAt, DateTime? LastFailureAt, string? LastStatus, string? LastError);

/// <summary>
/// In-memory gateway state shared by all requests (singleton):
/// per-model requests in the last minute (GW-03), models blocked until a reset time (GW-04),
/// and provider health for the status dots (AI-11).
/// Daily counts come from AI_REQUEST_LOG instead, so they survive restarts.
/// </summary>
public sealed class AiRuntimeState
{
    /// <summary>A provider that failed to connect is skipped for this long, then tried again.</summary>
    public static readonly TimeSpan OfflineFor = TimeSpan.FromSeconds(60);

    private readonly Lock _gate = new();
    private readonly Dictionary<int, Queue<DateTime>> _lastMinute = [];
    private readonly Dictionary<int, (DateTime Until, string Reason)> _blocked = [];
    private readonly Dictionary<int, ProviderHealth> _health = [];

    /// <summary>
    /// Reserves one request against a model's requests-per-minute limit.
    /// Returns false with the wait until a slot frees up when the model is predicted to be throttled.
    /// </summary>
    public bool TryReserve(int modelId, int rpm, DateTime now, out TimeSpan wait)
    {
        wait = TimeSpan.Zero;
        if (rpm <= 0) return true;
        lock (_gate)
        {
            if (!_lastMinute.TryGetValue(modelId, out var q)) _lastMinute[modelId] = q = new Queue<DateTime>();
            while (q.Count > 0 && now - q.Peek() >= TimeSpan.FromMinutes(1)) q.Dequeue();
            if (q.Count < rpm)
            {
                q.Enqueue(now);
                return true;
            }
            wait = q.Peek().AddMinutes(1) - now;
            return false;
        }
    }

    public int UsedThisMinute(int modelId, DateTime now)
    {
        lock (_gate)
            return _lastMinute.TryGetValue(modelId, out var q) ? q.Count(t => now - t < TimeSpan.FromMinutes(1)) : 0;
    }

    /// <summary>Don't send to this model until <paramref name="until"/> (daily limit hit, or a 429 cool-down).</summary>
    public void Block(int modelId, DateTime until, string reason)
    {
        lock (_gate) _blocked[modelId] = (until, reason);
    }

    public (DateTime Until, string Reason)? BlockedUntil(int modelId, DateTime now)
    {
        lock (_gate)
        {
            if (!_blocked.TryGetValue(modelId, out var b)) return null;
            if (b.Until > now) return b;
            _blocked.Remove(modelId);
            return null;
        }
    }

    public void ReportOk(int providerId, DateTime now)
    {
        lock (_gate)
        {
            var h = _health.GetValueOrDefault(providerId);
            _health[providerId] = new ProviderHealth(now, h?.LastFailureAt, h?.LastStatus, h?.LastError);
        }
    }

    public void ReportFailure(int providerId, DateTime now, string status, string? error)
    {
        lock (_gate)
        {
            var h = _health.GetValueOrDefault(providerId);
            _health[providerId] = new ProviderHealth(h?.LastOkAt, now, status, error);
        }
    }

    public ProviderHealth? Health(int providerId)
    {
        lock (_gate) return _health.GetValueOrDefault(providerId);
    }

    /// <summary>The provider could not be reached recently and has not succeeded since.</summary>
    public bool IsOffline(int providerId, DateTime now)
    {
        var h = Health(providerId);
        return h is { LastFailureAt: { } failed, LastStatus: "Unreachable" }
               && now - failed < OfflineFor
               && (h.LastOkAt is null || h.LastOkAt < failed);
    }
}
