using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using VISUALLabAI.Application.Ai;
using VISUALLabAI.Application.Common;
using VISUALLabAI.Domain.Ai;
using VISUALLabAI.Infrastructure.Persistence;

namespace VISUALLabAI.Infrastructure.Ai;

/// <summary>Settings → AI Providers (FR-ADM-04, GW-17..19): everything editable without redeploying (C-03).</summary>
public sealed class AiAdminService(
    VisuaLabDbContext db,
    AiUsage usage,
    AiRuntimeState runtime,
    AiKeyResolver keys,
    IChatClientFactory clients,
    TimeProvider clock) : IAiAdminService
{
    /// <summary>Roles an admin can give a model. "Test" is internal.</summary>
    private static readonly AiFeature[] AssignableRoles = [AiFeature.Chat, AiFeature.Narration, AiFeature.QuizDraft, AiFeature.Commands];

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<AiAdminOverviewDto> GetOverviewAsync(CancellationToken ct)
    {
        var settings = await AiSettingsStore.GetAsync(db, ct);
        var providers = await db.AiProviders.AsNoTracking().Include(p => p.Models)
            .OrderBy(p => p.Priority).ThenBy(p => p.AiProviderId)
            .ToListAsync(ct);
        var allModels = providers.SelectMany(p => p.Models.Select(m => { m.Provider = p; return m; })).ToList();
        var now = Now;
        var used = await usage.DailyUsedAsync(allModels, now, ct);

        var providerDtos = providers.Select(p =>
        {
            var models = p.Models.OrderBy(m => m.SortOrder).ThenBy(m => m.AiModelId).Select(m =>
            {
                var status = usage.ModelStatus(m, used[m.AiModelId], settings.UseLocalWhenOffline, now);
                return new AiModelAdminDto(m.AiModelId, m.ModelKey, m.DisplayName, RoleNames(m.FeatureRoles),
                    m.RpmLimit, m.RpdLimit, m.MaxOutputTokens, m.IsEnabled, m.StudentSelectable, used[m.AiModelId], status);
            }).ToList();

            var health = runtime.Health(p.AiProviderId);
            string status;
            if (!p.IsEnabled || (p.IsLocal && !settings.UseLocalWhenOffline)) status = AiUsage.Disabled;
            else if (!keys.IsConfigured(p)) status = AiUsage.NoKey;
            else status = models.Count == 0 ? AiUsage.Disabled : AiUsage.Best(models.Where(m => m.IsEnabled).Select(m => m.Status));

            var lastError = health?.LastFailureAt is { } failed && (health.LastOkAt is null || health.LastOkAt < failed)
                ? health.LastError : null;
            var resets = p.IsLocal || models.All(m => m.RpdLimit is null)
                ? null
                : AiTime.ClockLabel(AiTime.NextResetUtc(p.ResetTimeZone, now), settings.QuotaTimeZone);

            return new AiProviderAdminDto(p.AiProviderId, p.Name, p.ApiStyle, p.BaseUrl, p.ApiKeySecretRef,
                keys.IsConfigured(p), p.Priority, p.ResetTimeZone, resets, p.IsLocal, p.IsEnabled, status, lastError, models);
        }).ToList();

        var (today, bySource) = await TodayAsync(settings, now, ct);
        return new AiAdminOverviewDto(ToDto(settings), providerDtos, today, bySource,
            AssignableRoles.Select(r => r.ToString()).ToList());
    }

    /// <summary>"Today" on the school's clock: requests, cache share, fallbacks, rate limits, answers by source (FR-ADM-07).</summary>
    private async Task<(AiTodayStatsDto, IReadOnlyList<AiSourceCountDto>)> TodayAsync(AiSettings s, DateTime now, CancellationToken ct)
    {
        var start = AiTime.DayStartUtc(s.QuotaTimeZone, now);
        var rows = await db.AiRequestLogs.AsNoTracking()
            .Where(l => l.CreatedAt >= start && l.Feature != AiFeature.Test)
            .Select(l => new { l.RequestId, l.Status, l.CacheHit, l.WasFallback, l.ProviderName })
            .ToListAsync(ct);

        var requests = rows.Select(r => r.RequestId).Distinct().Count();
        var cached = rows.Count(r => r.CacheHit);
        var stats = new AiTodayStatsDto(
            requests,
            requests == 0 ? 0 : (int)Math.Round(100.0 * cached / requests),
            rows.Count(r => r.Status == AiLogStatus.Ok && r.WasFallback),
            rows.Count(r => r.Status is AiLogStatus.RateLimited or AiLogStatus.DailyLimit));

        var sources = new List<AiSourceCountDto>();
        if (cached > 0) sources.Add(new AiSourceCountDto("Cache", cached));
        sources.AddRange(rows.Where(r => r.Status == AiLogStatus.Ok)
            .GroupBy(r => r.ProviderName ?? "?")
            .Select(g => new AiSourceCountDto(g.Key, g.Count()))
            .OrderByDescending(x => x.Count));
        return (stats, sources);
    }

    public async Task<ServiceResult<AiAdminOverviewDto>> UpdateSettingsAsync(AiSettingsDto dto, CancellationToken ct)
    {
        if (!Enum.TryParse<AiRoutingMode>(dto.RoutingMode, ignoreCase: true, out var mode))
            return Fail(ServiceError.Invalid, "Choose Auto, Fixed Model or Per Feature.");
        if (dto.DailyStudentLimit is < 0 or > 1000)
            return Fail(ServiceError.Invalid, "The daily limit per student must be between 0 and 1,000.");
        if (dto.MaxQueueWaitSeconds is < 0 or > 120)
            return Fail(ServiceError.Invalid, "The queue wait must be between 0 and 120 seconds.");

        var modelIds = await db.AiModels.Select(m => m.AiModelId).ToListAsync(ct);
        int? Known(int? id) => id is not null && modelIds.Contains(id.Value) ? id : null;
        if (mode == AiRoutingMode.FixedModel && Known(dto.FixedModelId) is null)
            return Fail(ServiceError.Invalid, "Choose the model to use for every request.");

        var s = await AiSettingsStore.GetAsync(db, ct);
        s.RoutingMode = mode;
        s.FixedModelId = Known(dto.FixedModelId);
        s.ChatModelId = Known(dto.ChatModelId);
        s.NarrationModelId = Known(dto.NarrationModelId);
        s.CommandsModelId = Known(dto.CommandsModelId);
        s.QuizDraftModelId = Known(dto.QuizDraftModelId);
        s.FallbackOnRateLimit = dto.FallbackOnRateLimit;
        s.UseCacheFirst = dto.UseCacheFirst;
        s.UseLocalWhenOffline = dto.UseLocalWhenOffline;
        s.StudentsMayChooseModel = dto.StudentsMayChooseModel;
        s.DailyStudentLimit = dto.DailyStudentLimit;
        s.MaxQueueWaitSeconds = dto.MaxQueueWaitSeconds;
        await db.SaveChangesAsync(ct);
        return await OverviewAsync(ct);
    }

    public async Task<ServiceResult<AiAdminOverviewDto>> CreateProviderAsync(AiProviderEditRequest req, CancellationToken ct)
    {
        var error = Validate(req);
        if (error is not null) return Fail(ServiceError.Invalid, error);
        if (await db.AiProviders.AnyAsync(p => p.Name == req.Name.Trim(), ct))
            return Fail(ServiceError.Conflict, "A provider with that name already exists.");

        var next = (await db.AiProviders.MaxAsync(p => (int?)p.Priority, ct) ?? 0) + 1;
        var p = new AiProvider { Name = "", BaseUrl = "", Priority = next };
        Apply(p, req);
        db.AiProviders.Add(p);
        await db.SaveChangesAsync(ct);
        return await OverviewAsync(ct);
    }

    public async Task<ServiceResult<AiAdminOverviewDto>> UpdateProviderAsync(int id, AiProviderEditRequest req, CancellationToken ct)
    {
        var p = await db.AiProviders.FindAsync([id], ct);
        if (p is null) return Fail(ServiceError.NotFound, "Provider not found.");
        var error = Validate(req);
        if (error is not null) return Fail(ServiceError.Invalid, error);
        if (await db.AiProviders.AnyAsync(x => x.AiProviderId != id && x.Name == req.Name.Trim(), ct))
            return Fail(ServiceError.Conflict, "A provider with that name already exists.");

        Apply(p, req);
        await db.SaveChangesAsync(ct);
        return await OverviewAsync(ct);
    }

    public async Task<ServiceResult<AiAdminOverviewDto>> DeleteProviderAsync(int id, CancellationToken ct)
    {
        var p = await db.AiProviders.Include(x => x.Models).FirstOrDefaultAsync(x => x.AiProviderId == id, ct);
        if (p is null) return Fail(ServiceError.NotFound, "Provider not found.");
        await ForgetModelsAsync(p.Models.Select(m => m.AiModelId).ToList(), ct);
        db.AiProviders.Remove(p);   // models cascade; request logs keep their copied names
        await db.SaveChangesAsync(ct);
        await RenumberAsync(ct);
        return await OverviewAsync(ct);
    }

    public async Task<ServiceResult<AiAdminOverviewDto>> MoveProviderAsync(int id, int direction, CancellationToken ct)
    {
        var all = await db.AiProviders.OrderBy(p => p.Priority).ThenBy(p => p.AiProviderId).ToListAsync(ct);
        var i = all.FindIndex(p => p.AiProviderId == id);
        if (i < 0) return Fail(ServiceError.NotFound, "Provider not found.");
        var j = i + Math.Sign(direction);
        if (j >= 0 && j < all.Count) (all[i], all[j]) = (all[j], all[i]);
        for (var k = 0; k < all.Count; k++) all[k].Priority = k + 1;
        await db.SaveChangesAsync(ct);
        return await OverviewAsync(ct);
    }

    public async Task<ServiceResult<AiAdminOverviewDto>> CreateModelAsync(int providerId, AiModelEditRequest req, CancellationToken ct)
    {
        if (!await db.AiProviders.AnyAsync(p => p.AiProviderId == providerId, ct))
            return Fail(ServiceError.NotFound, "Provider not found.");
        var error = Validate(req);
        if (error is not null) return Fail(ServiceError.Invalid, error);
        if (await db.AiModels.AnyAsync(m => m.AiProviderId == providerId && m.ModelKey == req.ModelKey.Trim(), ct))
            return Fail(ServiceError.Conflict, "This provider already has that model.");   // DR-07

        var next = (await db.AiModels.Where(m => m.AiProviderId == providerId).MaxAsync(m => (int?)m.SortOrder, ct) ?? 0) + 1;
        var m = new AiModel { AiProviderId = providerId, ModelKey = "", DisplayName = "", SortOrder = next };
        Apply(m, req);
        db.AiModels.Add(m);
        await db.SaveChangesAsync(ct);
        return await OverviewAsync(ct);
    }

    public async Task<ServiceResult<AiAdminOverviewDto>> UpdateModelAsync(int id, AiModelEditRequest req, CancellationToken ct)
    {
        var m = await db.AiModels.FindAsync([id], ct);
        if (m is null) return Fail(ServiceError.NotFound, "Model not found.");
        var error = Validate(req);
        if (error is not null) return Fail(ServiceError.Invalid, error);
        if (await db.AiModels.AnyAsync(x => x.AiModelId != id && x.AiProviderId == m.AiProviderId && x.ModelKey == req.ModelKey.Trim(), ct))
            return Fail(ServiceError.Conflict, "This provider already has that model.");

        Apply(m, req);
        await db.SaveChangesAsync(ct);
        return await OverviewAsync(ct);
    }

    public async Task<ServiceResult<AiAdminOverviewDto>> DeleteModelAsync(int id, CancellationToken ct)
    {
        var m = await db.AiModels.FindAsync([id], ct);
        if (m is null) return Fail(ServiceError.NotFound, "Model not found.");
        await ForgetModelsAsync([id], ct);
        db.AiModels.Remove(m);
        await db.SaveChangesAsync(ct);
        return await OverviewAsync(ct);
    }

    /// <summary>
    /// "Test connection" (GW-19): one tiny request to the provider's first enabled model. It's logged like any
    /// other request because it counts against the provider's limits.
    /// </summary>
    public async Task<ServiceResult<AiTestResultDto>> TestProviderAsync(int id, int actingUserId, CancellationToken ct)
    {
        var p = await db.AiProviders.AsNoTracking().Include(x => x.Models).FirstOrDefaultAsync(x => x.AiProviderId == id, ct);
        if (p is null) return ServiceResult<AiTestResultDto>.Fail(ServiceError.NotFound, "Provider not found.");
        var model = p.Models.Where(m => m.IsEnabled).OrderBy(m => m.SortOrder).FirstOrDefault()
                    ?? p.Models.OrderBy(m => m.SortOrder).FirstOrDefault();
        if (model is null) return Ok(new AiTestResultDto(false, "Add a model to this provider first.", null));
        model.Provider = p;

        if (!keys.IsConfigured(p))
        {
            var where = AiKeyResolver.IsAllowedRef(p.ApiKeySecretRef) ? p.ApiKeySecretRef : $"{AiKeyResolver.Section}:{Compact(p.Name)}";
            return Ok(new AiTestResultDto(false,
                $"No API key found. On the server, run: dotnet user-secrets set \"{where}\" \"<your key>\" " +
                $"(or set the environment variable {where!.Replace(":", "__")}), then test again.", null));
        }

        var settings = await AiSettingsStore.GetAsync(db, ct);
        var row = new AiRequestLog
        {
            RequestId = Guid.NewGuid(),
            UserPseudoId = AiGateway.Pseudonym(settings.PseudonymSalt, actingUserId),
            Feature = AiFeature.Test,
            AiModelId = model.AiModelId,
            ProviderName = p.Name,
            ModelKey = model.ModelKey,
            Status = AiLogStatus.Ok,
            CreatedAt = Now,
        };
        var sw = Stopwatch.StartNew();
        AiTestResultDto result;
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(20));
            var client = clients.Create(p, model, keys.Get(p));
            var response = await client.GetResponseAsync(
                [new ChatMessage(ChatRole.User, "Reply with the single word OK.")],
                new ChatOptions { ModelId = model.ModelKey, MaxOutputTokens = 64, Temperature = 0 },
                timeout.Token);
            row.LatencyMs = (int)sw.ElapsedMilliseconds;
            row.PromptTokens = (int)(response.Usage?.InputTokenCount ?? 0);
            row.CompletionTokens = (int)(response.Usage?.OutputTokenCount ?? 0);
            runtime.ReportOk(p.AiProviderId, Now);
            result = new AiTestResultDto(true, $"Connected. {model.ModelKey} answered in {row.LatencyMs:N0} ms.", row.LatencyMs);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            row.LatencyMs = (int)sw.ElapsedMilliseconds;
            row.Status = AiErrors.Classify(ex);
            var message = AiErrors.HttpStatus(ex) switch
            {
                429 => "Connected, but the provider is rate-limiting right now (HTTP 429). It will be used again when the limit resets.",
                401 or 403 => $"The provider rejected the API key in {p.ApiKeySecretRef}. Check the key and try again.",
                404 => $"Connected, but the model \"{model.ModelKey}\" wasn't found. Check the model id on the provider's console.",
                >= 500 and var s => $"The provider had a server error (HTTP {s}). Try again later.",
                > 0 and var s => $"The provider answered HTTP {s}: {Short(ex.Message)}",
                _ => $"Couldn't reach {p.BaseUrl}. Check the address and that the server is running.",
            };
            row.Error = Short(ex.Message);
            runtime.ReportFailure(p.AiProviderId, Now, row.Status, row.Error);
            result = new AiTestResultDto(row.Status is AiLogStatus.RateLimited or AiLogStatus.DailyLimit, message, row.LatencyMs);
        }

        db.AiRequestLogs.Add(row);
        await db.SaveChangesAsync(CancellationToken.None);
        return Ok(result);
    }

    // ------------------------------------------------------------------------------------------------

    private static string? Validate(AiProviderEditRequest r)
    {
        if (string.IsNullOrWhiteSpace(r.Name) || r.Name.Trim().Length > 80) return "Give the provider a name (up to 80 characters).";
        if (!Uri.TryCreate(r.BaseUrl?.Trim(), UriKind.Absolute, out var uri) || uri.Scheme is not ("https" or "http"))
            return "Enter the provider's OpenAI-compatible base URL, e.g. https://api.groq.com/openai/v1";
        if (uri.Scheme == "http" && !r.IsLocal)
            return "Internet providers must use https. Plain http is only allowed for a lab server.";
        if (!string.IsNullOrWhiteSpace(r.ApiKeySecretRef) && !AiKeyResolver.IsAllowedRef(r.ApiKeySecretRef.Trim()))
            return $"The key reference must look like {AiKeyResolver.Section}:Groq (letters, numbers, - _ . :).";
        if (string.IsNullOrWhiteSpace(r.ApiKeySecretRef) && !r.IsLocal)
            return $"Internet providers need a key reference, e.g. {AiKeyResolver.Section}:{Compact(r.Name)}.";
        if (!string.IsNullOrWhiteSpace(r.ResetTimeZone) && !AiTime.IsKnownZone(r.ResetTimeZone.Trim()))
            return "Unknown time zone. Use an IANA name such as America/Los_Angeles, UTC or Asia/Manila.";
        return null;
    }

    private static string? Validate(AiModelEditRequest r)
    {
        if (string.IsNullOrWhiteSpace(r.ModelKey) || r.ModelKey.Trim().Length > 120) return "Enter the provider's model id.";
        if (r.RpmLimit is < 1 or > 10_000) return "Requests per minute must be between 1 and 10,000.";
        if (r.RpdLimit is < 1 or > 1_000_000) return "Requests per day must be at least 1 (leave it empty for no daily cap).";
        if (r.MaxOutputTokens is < 16 or > 32_000) return "Max output tokens must be between 16 and 32,000.";
        if (r.Roles?.Any(x => !Enum.TryParse<AiFeature>(x, true, out var f) || !AssignableRoles.Contains(f)) == true)
            return "Unknown feature role.";
        return null;
    }

    private static void Apply(AiProvider p, AiProviderEditRequest r)
    {
        p.Name = r.Name.Trim();
        p.BaseUrl = r.BaseUrl.Trim();
        p.ApiKeySecretRef = string.IsNullOrWhiteSpace(r.ApiKeySecretRef) ? null : r.ApiKeySecretRef.Trim();
        p.ResetTimeZone = string.IsNullOrWhiteSpace(r.ResetTimeZone) ? "UTC" : r.ResetTimeZone.Trim();
        p.IsLocal = r.IsLocal;
        p.IsEnabled = r.IsEnabled;
    }

    private static void Apply(AiModel m, AiModelEditRequest r)
    {
        m.ModelKey = r.ModelKey.Trim();
        m.DisplayName = string.IsNullOrWhiteSpace(r.DisplayName) ? m.ModelKey : r.DisplayName.Trim();
        m.FeatureRoles = (r.Roles ?? []).Aggregate(AiFeature.None, (acc, x) => acc | Enum.Parse<AiFeature>(x, true));
        m.RpmLimit = r.RpmLimit;
        m.RpdLimit = r.RpdLimit;
        m.MaxOutputTokens = r.MaxOutputTokens;
        m.IsEnabled = r.IsEnabled;
        m.StudentSelectable = r.StudentSelectable;
    }

    /// <summary>Clears settings that point at models about to be deleted.</summary>
    private async Task ForgetModelsAsync(List<int> ids, CancellationToken ct)
    {
        var s = await AiSettingsStore.GetAsync(db, ct);
        int? Keep(int? id) => id is not null && ids.Contains(id.Value) ? null : id;
        s.FixedModelId = Keep(s.FixedModelId);
        if (s.RoutingMode == AiRoutingMode.FixedModel && s.FixedModelId is null) s.RoutingMode = AiRoutingMode.Auto;
        s.ChatModelId = Keep(s.ChatModelId);
        s.NarrationModelId = Keep(s.NarrationModelId);
        s.CommandsModelId = Keep(s.CommandsModelId);
        s.QuizDraftModelId = Keep(s.QuizDraftModelId);
    }

    private async Task RenumberAsync(CancellationToken ct)
    {
        var all = await db.AiProviders.OrderBy(p => p.Priority).ThenBy(p => p.AiProviderId).ToListAsync(ct);
        for (var k = 0; k < all.Count; k++) all[k].Priority = k + 1;
        await db.SaveChangesAsync(ct);
    }

    private static IReadOnlyList<string> RoleNames(AiFeature roles) =>
        AssignableRoles.Where(r => roles.HasFlag(r)).Select(r => r.ToString()).ToList();

    private static AiSettingsDto ToDto(AiSettings s) => new(s.RoutingMode.ToString(), s.FixedModelId, s.ChatModelId,
        s.NarrationModelId, s.CommandsModelId, s.QuizDraftModelId, s.FallbackOnRateLimit, s.UseCacheFirst,
        s.UseLocalWhenOffline, s.StudentsMayChooseModel, s.DailyStudentLimit, s.MaxQueueWaitSeconds);

    private static string Compact(string name) => new(name.Where(char.IsAsciiLetterOrDigit).ToArray());

    private static string Short(string s) => s.Length > 300 ? s[..300] + "…" : s;

    private async Task<ServiceResult<AiAdminOverviewDto>> OverviewAsync(CancellationToken ct) =>
        ServiceResult<AiAdminOverviewDto>.Success(await GetOverviewAsync(ct));

    private static ServiceResult<AiAdminOverviewDto> Fail(ServiceError e, string m) => ServiceResult<AiAdminOverviewDto>.Fail(e, m);

    private static ServiceResult<AiTestResultDto> Ok(AiTestResultDto r) => ServiceResult<AiTestResultDto>.Success(r);
}
