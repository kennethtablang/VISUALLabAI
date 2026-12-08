using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Channels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using VISUALLabAI.Application.Ai;
using VISUALLabAI.Domain.Ai;
using VISUALLabAI.Infrastructure.Persistence;

namespace VISUALLabAI.Infrastructure.Ai;

/// <summary>
/// The AI Gateway (SRS §5.2). One request flows:
/// cache (GW-05) → student quota (GW-07) → routing plan (GW-17/18) → for each candidate model:
/// skip if predicted throttled or exhausted (GW-03/04), else call; on 429/5xx/unreachable fall back (GW-02).
/// If everything is only throttled briefly, wait up to the configured time (GW-09); if nothing is reachable,
/// report "unavailable" so the page keeps working without AI (GW-10). Every attempt is logged (GW-15).
/// </summary>
public sealed class AiGateway(
    VisuaLabDbContext db,
    AiRuntimeState runtime,
    AiUsage usage,
    IChatClientFactory clients,
    AiKeyResolver keys,
    TimeProvider clock,
    ILogger<AiGateway> log) : IAiService
{
    public static readonly TimeSpan AttemptTimeout = TimeSpan.FromSeconds(40);
    private static readonly TimeSpan CacheLifetime = TimeSpan.FromDays(60);
    private static readonly TimeSpan RateLimitCoolDown = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan AuthFailureCoolDown = TimeSpan.FromMinutes(10);

    public const string UnavailableMessage =
        "AI temporarily unavailable. The animation, code highlighting and step narration all still work.";

    public Task<AiOutcome> CompleteAsync(AiRequest request, CancellationToken ct) => RunAsync(request, onDelta: null, ct);

    public async IAsyncEnumerable<AiStreamChunk> StreamAsync(AiRequest request, [EnumeratorCancellation] CancellationToken ct)
    {
        var deltas = Channel.CreateUnbounded<string>(new UnboundedChannelOptions { SingleReader = true, SingleWriter = true });

        async Task<AiOutcome> Produce()
        {
            try { return await RunAsync(request, d => deltas.Writer.TryWrite(d), ct); }
            finally { deltas.Writer.TryComplete(); }
        }

        var run = Produce();
        await foreach (var d in deltas.Reader.ReadAllAsync(ct))
            yield return new AiStreamChunk(d, null);
        yield return new AiStreamChunk(null, await run);
    }

    // ------------------------------------------------------------------------------------------------

    private sealed record Candidate(AiModel Model)
    {
        public AiProvider Provider => Model.Provider!;
    }

    private async Task<AiOutcome> RunAsync(AiRequest r, Action<string>? onDelta, CancellationToken ct)
    {
        var started = Stopwatch.StartNew();
        var now = Now();
        var settings = await AiSettingsStore.GetAsync(db, ct);
        var template = await db.AiPromptTemplates.AsNoTracking()
            .Where(t => t.TemplateKey == r.TemplateKey && t.IsActive)
            .OrderByDescending(t => t.Version)
            .FirstOrDefaultAsync(ct);
        if (template is null)
            return AiOutcome.Fail(AiFailure.Unavailable, "This AI feature isn't set up yet. Ask your administrator.");

        var requestId = Guid.NewGuid();
        var pseudoId = Pseudonym(settings.PseudonymSalt, r.UserId);
        var cacheKey = PromptText.CacheKey(template.TemplateKey, template.Version, r.CacheDiscriminator, r.Level, r.Language);
        var quotaDay = AiTime.LocalDate(settings.QuotaTimeZone, now);

        AiRequestLog NewLog(string status) => new()
        {
            RequestId = requestId,
            UserPseudoId = pseudoId,
            Feature = r.Feature,
            TemplateKey = template.TemplateKey,
            TemplateVersion = template.Version,
            TopicKey = r.TopicKey,
            Status = status,
            CreatedAt = Now(),
        };

        // 1) Cache first: no provider call and no quota (GW-05, AC-GW-05).
        if (settings.UseCacheFirst)
        {
            var hit = await db.AiResponseCache.AsNoTracking()
                .Where(c => c.CacheKey == cacheKey && (c.ExpiresAt == null || c.ExpiresAt > now))
                .Select(c => new { c.AiResponseCacheId, c.ResponseText, c.ProviderName, c.ModelKey })
                .FirstOrDefaultAsync(ct);
            if (hit is not null)
            {
                await db.AiResponseCache.Where(c => c.AiResponseCacheId == hit.AiResponseCacheId)
                    .ExecuteUpdateAsync(s => s.SetProperty(c => c.HitCount, c => c.HitCount + 1), ct);
                var row = NewLog(AiLogStatus.CacheHit);
                row.CacheHit = true;
                row.ProviderName = hit.ProviderName;
                row.ModelKey = hit.ModelKey;
                row.LatencyMs = (int)started.ElapsedMilliseconds;
                db.AiRequestLogs.Add(row);
                await db.SaveChangesAsync(ct);

                onDelta?.Invoke(hit.ResponseText);
                var left = r.QuotaExempt ? (int?)null : settings.DailyStudentLimit - await UsedAsync(r.UserId, quotaDay, ct);
                return AiOutcome.Ok(new AiResult(hit.ResponseText, hit.ProviderName, hit.ModelKey,
                    FromCache: true, WasFallback: false, QuotaRemaining: left is null ? null : Math.Max(0, left.Value),
                    CacheId: hit.AiResponseCacheId));
            }
        }

        // 2) Student quota (GW-07).
        if (!r.QuotaExempt && await UsedAsync(r.UserId, quotaDay, ct) >= settings.DailyStudentLimit)
        {
            return AiOutcome.Fail(AiFailure.QuotaExceeded,
                $"You've used today's {settings.DailyStudentLimit} AI requests. Answers that were already given still load, " +
                "and the visualization works as usual. Your requests reset at midnight.");
        }

        // 3) Routing plan (GW-17, GW-18).
        var (candidates, fallbackAllowed, chosenModelId) = await PlanAsync(settings, r, ct);
        if (candidates.Count == 0)
            return AiOutcome.Fail(AiFailure.Unavailable, UnavailableMessage);

        var dailyUsed = await usage.DailyUsedAsync(candidates.Select(c => c.Model).ToList(), now, ct);
        var messages = new List<ChatMessage>
        {
            new(ChatRole.System, PromptText.Render(template.SystemPrompt, r.Variables)),
            new(ChatRole.User, PromptText.Render(template.UserPromptTemplate, r.Variables)),
        };

        var attempts = new List<AiRequestLog>();
        var waitedInQueue = false;
        TimeSpan? soonest;
        var streamed = false;

        while (true)
        {
            soonest = null;
            foreach (var c in candidates)
            {
                if (!fallbackAllowed && attempts.Count > 0) break;
                now = Now();

                // Pre-flight checks: skip without spending a request (GW-03, GW-04).
                if (!keys.IsConfigured(c.Provider) || runtime.IsOffline(c.Provider.AiProviderId, now)) continue;
                if (runtime.BlockedUntil(c.Model.AiModelId, now) is not null) continue;
                if (c.Model.RpdLimit is { } cap && dailyUsed.GetValueOrDefault(c.Model.AiModelId) >= cap)
                {
                    runtime.Block(c.Model.AiModelId, AiTime.NextResetUtc(c.Provider.ResetTimeZone, now), "Daily limit reached");
                    continue;
                }
                if (!runtime.TryReserve(c.Model.AiModelId, c.Model.RpmLimit, now, out var wait))
                {
                    soonest = soonest is null || wait < soonest ? wait : soonest;
                    continue;
                }

                // Send.
                var row = NewLog(AiLogStatus.Ok);
                row.AiModelId = c.Model.AiModelId;
                row.ProviderName = c.Provider.Name;
                row.ModelKey = c.Model.ModelKey;
                // A fallback: an earlier attempt failed, or the user's chosen model couldn't be used (GW-18).
                row.WasFallback = attempts.Count > 0 || (chosenModelId is not null && c.Model.AiModelId != chosenModelId);
                attempts.Add(row);
                dailyUsed[c.Model.AiModelId] = dailyUsed.GetValueOrDefault(c.Model.AiModelId) + 1;

                var options = new ChatOptions
                {
                    ModelId = c.Model.ModelKey,
                    MaxOutputTokens = Math.Max(16, Math.Min(template.MaxTokens, c.Model.MaxOutputTokens)),   // GW-12
                    Temperature = 0.3f,
                };
                var sw = Stopwatch.StartNew();
                var emitted = false;
                try
                {
                    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    timeout.CancelAfter(AttemptTimeout);
                    var client = clients.Create(c.Provider, c.Model, keys.Get(c.Provider));
                    string text;
                    UsageDetails? used;
                    if (onDelta is null)
                    {
                        var response = await client.GetResponseAsync(messages, options, timeout.Token);
                        text = response.Text;
                        used = response.Usage;
                    }
                    else
                    {
                        var sb = new StringBuilder();
                        used = null;
                        await foreach (var update in client.GetStreamingResponseAsync(messages, options, timeout.Token))
                        {
                            var piece = update.Text;
                            if (!string.IsNullOrEmpty(piece))
                            {
                                sb.Append(piece);
                                onDelta(piece);
                                emitted = streamed = true;
                            }
                            foreach (var u in update.Contents.OfType<UsageContent>()) used = u.Details;
                        }
                        text = sb.ToString();
                    }

                    text = PromptText.CleanOutput(text);
                    if (string.IsNullOrWhiteSpace(text)) throw new InvalidOperationException("The model returned an empty answer.");

                    row.LatencyMs = (int)sw.ElapsedMilliseconds;
                    row.PromptTokens = (int)(used?.InputTokenCount ?? 0);
                    row.CompletionTokens = (int)(used?.OutputTokenCount ?? 0);
                    runtime.ReportOk(c.Provider.AiProviderId, Now());

                    var remaining = r.QuotaExempt ? (int?)null : settings.DailyStudentLimit - await ConsumeAsync(r.UserId, quotaDay, ct);
                    db.AiRequestLogs.AddRange(attempts);
                    await db.SaveChangesAsync(ct);
                    var cacheId = await StoreAsync(cacheKey, template.AiPromptTemplateId, r.TopicKey, text, c, ct);

                    return AiOutcome.Ok(new AiResult(text, c.Provider.Name, c.Model.ModelKey, FromCache: false,
                        WasFallback: row.WasFallback, QuotaRemaining: remaining is null ? null : Math.Max(0, remaining.Value),
                        CacheId: cacheId));
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    row.Status = AiLogStatus.Error;
                    row.Error = "Cancelled by the user.";
                    row.LatencyMs = (int)sw.ElapsedMilliseconds;
                    await SaveAttemptsAsync(attempts);
                    throw;
                }
                catch (Exception ex)
                {
                    row.LatencyMs = (int)sw.ElapsedMilliseconds;
                    OnFailure(c, row, ex);
                    // Text already reached the browser: switching models mid-answer would be confusing.
                    if (emitted) break;
                }
            }

            // Everything left is only rate-limited for a few seconds: wait once in the queue (GW-09).
            if (!streamed && !waitedInQueue && soonest is { } w && w <= TimeSpan.FromSeconds(settings.MaxQueueWaitSeconds))
            {
                waitedInQueue = true;
                await Task.Delay(w + TimeSpan.FromMilliseconds(250), clock, ct);
                continue;
            }
            break;
        }

        await SaveAttemptsAsync(attempts);

        if (streamed)
            return AiOutcome.Fail(AiFailure.Unavailable, "The answer was cut off. Please try again.");

        // Something frees up within a minute: say "busy" rather than "unavailable" (GW-09).
        if (soonest is not null)
        {
            var seconds = (int)Math.Ceiling(soonest!.Value.TotalSeconds);
            return AiOutcome.Fail(AiFailure.Busy,
                $"AI is busy. Try again in about {seconds} seconds. The visualization still works!", seconds);
        }
        return AiOutcome.Fail(AiFailure.Unavailable, UnavailableMessage);
    }

    private async Task SaveAttemptsAsync(List<AiRequestLog> attempts)
    {
        if (attempts.Count == 0) return;
        db.AiRequestLogs.AddRange(attempts.Where(a => db.Entry(a).State == EntityState.Detached));
        // Log even if the caller went away.
        await db.SaveChangesAsync(CancellationToken.None);
    }

    /// <summary>Classify a failed attempt and update runtime state so later requests skip the model (GW-02/04).</summary>
    private void OnFailure(Candidate c, AiRequestLog row, Exception ex)
    {
        var now = Now();
        var message = Describe(ex);
        row.Error = message.Length > 400 ? message[..400] : message;

        row.Status = AiErrors.Classify(ex);
        switch (row.Status)
        {
            case AiLogStatus.DailyLimit:
                // Don't touch it again until the provider's reset time (GW-04).
                runtime.Block(c.Model.AiModelId, AiTime.NextResetUtc(c.Provider.ResetTimeZone, now), "Daily limit reached");
                break;
            case AiLogStatus.RateLimited:
                runtime.Block(c.Model.AiModelId, now + (AiErrors.RetryAfter(ex) ?? RateLimitCoolDown), "Rate limited");
                break;
            case AiLogStatus.AuthFailed:
                runtime.Block(c.Model.AiModelId, now + AuthFailureCoolDown, "API key rejected");
                break;
        }

        runtime.ReportFailure(c.Provider.AiProviderId, now, row.Status, row.Error);
        log.LogWarning("AI attempt failed: {Provider}/{Model} {Status}: {Error}",
            c.Provider.Name, c.Model.ModelKey, row.Status, row.Error);
    }

    private static string Describe(Exception ex) => ex switch
    {
        // The OpenAI SDK already starts its message with "HTTP 429 ..."; don't say it twice.
        _ when AiErrors.HttpStatus(ex) is { } status && !ex.Message.StartsWith("HTTP ", StringComparison.Ordinal)
            => $"HTTP {status}: {ex.Message}",
        OperationCanceledException => $"No answer within {AttemptTimeout.TotalSeconds:0} s.",
        _ => ex.Message,
    };

    private async Task<(List<Candidate> Candidates, bool FallbackAllowed, int? ChosenModelId)> PlanAsync(
        AiSettings s, AiRequest r, CancellationToken ct)
    {
        var models = await db.AiModels.AsNoTracking().Include(m => m.Provider)
            .Where(m => m.IsEnabled && m.Provider!.IsEnabled)
            .ToListAsync(ct);

        var ordered = models
            .Where(m => s.UseLocalWhenOffline || !m.Provider!.IsLocal)          // GW-11
            .OrderBy(m => m.Provider!.Priority).ThenBy(m => m.SortOrder).ThenBy(m => m.AiModelId)
            .ToList();
        var forFeature = ordered.Where(m => (m.FeatureRoles & r.Feature) != 0).ToList();
        if (forFeature.Count == 0) forFeature = ordered;

        var fallback = s.FallbackOnRateLimit;
        List<AiModel> list;
        switch (s.RoutingMode)
        {
            case AiRoutingMode.FixedModel:
                list = ordered.Where(m => m.AiModelId == s.FixedModelId).ToList();
                fallback = false;   // "one model for all requests, no switching"
                break;
            case AiRoutingMode.PerFeature:
                list = Promote(forFeature, ordered, FeatureModel(s, r.Feature));
                break;
            default:
                list = forFeature;
                break;
        }

        // The user's own pick goes first, if they're allowed to pick it (GW-18).
        int? chosen = null;
        if (s.RoutingMode != AiRoutingMode.FixedModel && r.PreferredModelId is { } preferred)
        {
            var pick = ordered.FirstOrDefault(m => m.AiModelId == preferred);
            if (pick is not null && (r.QuotaExempt || (s.StudentsMayChooseModel && pick.StudentSelectable)))
            {
                list = Promote(list, ordered, preferred);
                chosen = preferred;
            }
        }

        return (list.Select(m => new Candidate(m)).ToList(), fallback, chosen);
    }

    private static List<AiModel> Promote(List<AiModel> list, List<AiModel> all, int? modelId)
    {
        var first = modelId is null ? null : all.FirstOrDefault(m => m.AiModelId == modelId);
        if (first is null) return list;
        return [first, .. list.Where(m => m.AiModelId != first.AiModelId)];
    }

    private static int? FeatureModel(AiSettings s, AiFeature f) => f switch
    {
        AiFeature.Chat => s.ChatModelId,
        AiFeature.Narration => s.NarrationModelId,
        AiFeature.Commands => s.CommandsModelId,
        AiFeature.QuizDraft => s.QuizDraftModelId,
        _ => null,
    };

    private Task<int> UsedAsync(int userId, DateOnly day, CancellationToken ct) =>
        db.AiUserQuotas.Where(q => q.UserId == userId && q.QuotaDate == day).Select(q => q.RequestsUsed).FirstOrDefaultAsync(ct);

    /// <summary>Atomic increment (DR-03). Returns today's new count.</summary>
    private async Task<int> ConsumeAsync(int userId, DateOnly day, CancellationToken ct)
    {
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var updated = await db.AiUserQuotas.Where(q => q.UserId == userId && q.QuotaDate == day)
                .ExecuteUpdateAsync(s => s.SetProperty(q => q.RequestsUsed, q => q.RequestsUsed + 1), ct);
            if (updated == 0)
            {
                var row = new AiUserQuota { UserId = userId, QuotaDate = day, RequestsUsed = 1 };
                db.AiUserQuotas.Add(row);
                try
                {
                    await db.SaveChangesAsync(ct);
                    db.Entry(row).State = EntityState.Detached;
                    return 1;
                }
                catch (DbUpdateException)
                {
                    db.Entry(row).State = EntityState.Detached;   // another request created it first: increment instead
                    continue;
                }
            }
            return await UsedAsync(userId, day, ct);
        }
        return await UsedAsync(userId, day, ct);
    }

    /// <summary>Saves (or refreshes) the cached answer. Returns its id for 👍/👎 feedback.</summary>
    private async Task<long?> StoreAsync(string key, int templateId, string? topicKey, string text, Candidate c, CancellationToken ct)
    {
        var now = Now();
        var existing = await db.AiResponseCache.FirstOrDefaultAsync(x => x.CacheKey == key, ct);
        if (existing is not null)
        {
            existing.ResponseText = text;
            existing.ProviderName = c.Provider.Name;
            existing.ModelKey = c.Model.ModelKey;
            existing.CreatedAt = now;
            existing.ExpiresAt = now + CacheLifetime;
            await db.SaveChangesAsync(ct);
            return existing.AiResponseCacheId;
        }

        var entry = new AiResponseCache
        {
            CacheKey = key,
            AiPromptTemplateId = templateId,
            TopicKey = topicKey,
            ResponseText = text,
            ProviderName = c.Provider.Name,
            ModelKey = c.Model.ModelKey,
            CreatedAt = now,
            ExpiresAt = now + CacheLifetime,
        };
        db.AiResponseCache.Add(entry);
        try
        {
            await db.SaveChangesAsync(ct);
            return entry.AiResponseCacheId;
        }
        catch (DbUpdateException)
        {
            // Same question answered concurrently: keep the first answer.
            db.Entry(entry).State = EntityState.Detached;
            return await db.AiResponseCache.Where(x => x.CacheKey == key).Select(x => (long?)x.AiResponseCacheId).FirstOrDefaultAsync(ct);
        }
    }

    /// <summary>Pseudonymous, stable id for logs: no user id or name leaves the database in clear (GW-15, GW-P1).</summary>
    public static string Pseudonym(string salt, int userId) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{salt}:{userId}")))[..16];

    private DateTime Now() => clock.GetUtcNow().UtcDateTime;
}

/// <summary>Loads the single settings row, creating it on first use.</summary>
public static class AiSettingsStore
{
    public static async Task<AiSettings> GetAsync(VisuaLabDbContext db, CancellationToken ct)
    {
        var s = await db.AiSettings.OrderBy(x => x.AiSettingsId).FirstOrDefaultAsync(ct);
        if (s is not null) return s;
        s = new AiSettings { PseudonymSalt = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16)) };
        db.AiSettings.Add(s);
        await db.SaveChangesAsync(ct);
        return s;
    }
}
