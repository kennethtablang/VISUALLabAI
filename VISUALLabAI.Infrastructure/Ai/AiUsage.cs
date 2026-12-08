using Microsoft.EntityFrameworkCore;
using VISUALLabAI.Domain.Ai;
using VISUALLabAI.Infrastructure.Persistence;

namespace VISUALLabAI.Infrastructure.Ai;

/// <summary>Daily usage per model and the status shown by status dots (AI-11) and the admin screen.</summary>
public sealed class AiUsage(VisuaLabDbContext db, AiRuntimeState runtime, AiKeyResolver keys)
{
    public const string Available = "available";
    public const string Low = "low";
    public const string Exhausted = "exhausted";
    public const string Offline = "offline";
    public const string NoKey = "no-key";
    public const string Disabled = "disabled";

    /// <summary>"Low quota" once this share of the daily cap is used.</summary>
    private const double LowShare = 0.8;

    /// <summary>
    /// Requests sent to each model since the start of its provider's day (GW-04). Failed attempts count too:
    /// some free tiers (OpenRouter) charge them against the daily cap. Cache hits never reach a model.
    /// </summary>
    public async Task<Dictionary<int, int>> DailyUsedAsync(IReadOnlyCollection<AiModel> models, DateTime nowUtc, CancellationToken ct)
    {
        var used = models.ToDictionary(m => m.AiModelId, _ => 0);
        foreach (var group in models.GroupBy(m => AiTime.DayStartUtc(m.Provider!.ResetTimeZone, nowUtc)))
        {
            var ids = group.Select(m => m.AiModelId).ToList();
            var start = group.Key;
            var counts = await db.AiRequestLogs.AsNoTracking()
                .Where(l => l.AiModelId != null && ids.Contains(l.AiModelId.Value) && l.CreatedAt >= start && !l.CacheHit)
                .GroupBy(l => l.AiModelId!.Value)
                .Select(g => new { Id = g.Key, Count = g.Count() })
                .ToListAsync(ct);
            foreach (var c in counts) used[c.Id] = c.Count;
        }
        return used;
    }

    public string ModelStatus(AiModel m, int usedToday, bool localAllowed, DateTime nowUtc)
    {
        var p = m.Provider!;
        if (!p.IsEnabled || !m.IsEnabled || (p.IsLocal && !localAllowed)) return Disabled;
        if (!keys.IsConfigured(p)) return NoKey;
        if (runtime.IsOffline(p.AiProviderId, nowUtc)) return Offline;
        if (runtime.BlockedUntil(m.AiModelId, nowUtc) is not null) return Exhausted;
        if (m.RpdLimit is { } cap)
        {
            if (usedToday >= cap) return Exhausted;
            if (usedToday >= cap * LowShare) return Low;
        }
        return Available;
    }

    /// <summary>The best status among a provider's models represents the provider.</summary>
    public static string Best(IEnumerable<string> statuses) =>
        statuses.OrderBy(Rank).FirstOrDefault() ?? Disabled;

    public static int Rank(string status) => status switch
    {
        Available => 0,
        Low => 1,
        Exhausted => 2,
        Offline => 3,
        NoKey => 4,
        _ => 5,
    };

    public static bool IsUsable(string status) => status is Available or Low;
}
