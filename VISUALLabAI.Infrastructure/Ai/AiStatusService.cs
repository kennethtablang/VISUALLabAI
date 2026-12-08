using Microsoft.EntityFrameworkCore;
using VISUALLabAI.Application.Ai;
using VISUALLabAI.Application.Common;
using VISUALLabAI.Domain.Ai;
using VISUALLabAI.Infrastructure.Persistence;

namespace VISUALLabAI.Infrastructure.Ai;

/// <summary>What the AI Tutor panel needs: availability (GW-10), the model picker (AI-11) and the quota (GW-07).</summary>
public sealed class AiStatusService(VisuaLabDbContext db, AiUsage usage, TimeProvider clock) : IAiStatusService
{
    public async Task<AiStatusDto> GetAsync(int? userId, bool isStaff, bool isAdmin, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var settings = await AiSettingsStore.GetAsync(db, ct);
        var models = await db.AiModels.AsNoTracking().Include(m => m.Provider)
            .Where(m => m.IsEnabled && m.Provider!.IsEnabled)
            .ToListAsync(ct);
        models = models.Where(m => settings.UseLocalWhenOffline || !m.Provider!.IsLocal)
            .OrderBy(m => m.Provider!.Priority).ThenBy(m => m.SortOrder).ToList();
        var used = await usage.DailyUsedAsync(models, now, ct);
        var status = models.ToDictionary(m => m.AiModelId,
            m => usage.ModelStatus(m, used[m.AiModelId], settings.UseLocalWhenOffline, now));
        var available = status.Values.Any(AiUsage.IsUsable);

        if (userId is null)
            return new AiStatusDto(available, SignedIn: false, CanChooseModel: false, null, null, [], NoticeAccepted: false, CanManage: false);

        var user = await db.Users.AsNoTracking().Where(u => u.Id == userId)
            .Select(u => new { u.PreferredAiModelId, u.AiNoticeAcceptedAt })
            .FirstAsync(ct);

        var canChoose = settings.RoutingMode != AiRoutingMode.FixedModel && (isStaff || settings.StudentsMayChooseModel);
        // Models that aren't set up (no key, switched off) are an admin concern: keep them out of the picker.
        var pickable = canChoose
            ? models.Where(m => (isStaff || m.StudentSelectable)
                                && status[m.AiModelId] is not (AiUsage.NoKey or AiUsage.Disabled)).ToList()
            : [];
        var providers = pickable
            .GroupBy(m => m.AiProviderId)   // no-tracking queries give each model its own Provider instance
            .Select(g =>
            {
                var p = g.First().Provider!;
                var capped = g.Where(m => m.RpdLimit is not null).ToList();
                string? quotaText = p.IsLocal ? "no quota"
                    : capped.Count == 0 ? null
                    : $"{capped.Sum(m => Math.Max(0, m.RpdLimit!.Value - used[m.AiModelId])):N0} left today";
                return new AiPickerProviderDto(p.Name,
                    AiUsage.Best(g.Select(m => status[m.AiModelId])),
                    quotaText,
                    g.Select(m => new AiPickerModelDto(m.AiModelId, m.DisplayName, status[m.AiModelId],
                        AiUsage.IsUsable(status[m.AiModelId]))).ToList());
            })
            .ToList();

        var selected = canChoose && pickable.Any(m => m.AiModelId == user.PreferredAiModelId) ? user.PreferredAiModelId : null;

        AiQuotaDto? quota = null;
        if (!isStaff)
        {
            var day = AiTime.LocalDate(settings.QuotaTimeZone, now);
            var usedToday = await db.AiUserQuotas.Where(q => q.UserId == userId && q.QuotaDate == day)
                .Select(q => q.RequestsUsed).FirstOrDefaultAsync(ct);
            quota = new AiQuotaDto(usedToday, settings.DailyStudentLimit, Math.Max(0, settings.DailyStudentLimit - usedToday));
        }

        return new AiStatusDto(available, SignedIn: true, canChoose, selected, quota, providers,
            NoticeAccepted: user.AiNoticeAcceptedAt is not null, CanManage: isAdmin);
    }

    public async Task<(int? PreferredModelId, bool NoticeAccepted)> CallerInfoAsync(int userId, CancellationToken ct)
    {
        var u = await db.Users.AsNoTracking().Where(x => x.Id == userId)
            .Select(x => new { x.PreferredAiModelId, x.AiNoticeAcceptedAt })
            .FirstOrDefaultAsync(ct);
        return (u?.PreferredAiModelId, u?.AiNoticeAcceptedAt is not null);
    }

    public async Task<ServiceResult<AiStatusDto>> SetPreferenceAsync(int userId, int? modelId, bool isStaff, bool isAdmin, CancellationToken ct)
    {
        if (modelId is not null)
        {
            var settings = await AiSettingsStore.GetAsync(db, ct);
            if (!isStaff && !settings.StudentsMayChooseModel)
                return ServiceResult<AiStatusDto>.Fail(ServiceError.Forbidden, "Your school uses Auto for everyone.");
            var ok = await db.AiModels.AnyAsync(m => m.AiModelId == modelId && m.IsEnabled && m.Provider!.IsEnabled
                                                      && (isStaff || m.StudentSelectable), ct);
            if (!ok) return ServiceResult<AiStatusDto>.Fail(ServiceError.Invalid, "That model isn't available.");
        }

        await db.Users.Where(u => u.Id == userId)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.PreferredAiModelId, modelId), ct);
        return ServiceResult<AiStatusDto>.Success(await GetAsync(userId, isStaff, isAdmin, ct));
    }

    public Task AcceptNoticeAsync(int userId, CancellationToken ct) =>
        db.Users.Where(u => u.Id == userId && u.AiNoticeAcceptedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.AiNoticeAcceptedAt, clock.GetUtcNow().UtcDateTime), ct);

    public async Task<ServiceResult<bool>> FeedbackAsync(int userId, AiFeedbackRequest req, CancellationToken ct)
    {
        if (!await db.AiResponseCache.AnyAsync(c => c.AiResponseCacheId == req.CacheId, ct))
            return ServiceResult<bool>.Fail(ServiceError.NotFound, "That answer no longer exists.");

        var comment = string.IsNullOrWhiteSpace(req.Comment) ? null : PromptText.FenceUserInput(req.Comment, 500);
        var row = await db.AiFeedback.FirstOrDefaultAsync(f => f.AiResponseCacheId == req.CacheId && f.UserId == userId, ct);
        if (row is null)
        {
            db.AiFeedback.Add(new AiFeedback { AiResponseCacheId = req.CacheId, UserId = userId, IsHelpful = req.Helpful, Comment = comment });
        }
        else
        {
            row.IsHelpful = req.Helpful;
            row.Comment = comment ?? row.Comment;
            row.CreatedAt = clock.GetUtcNow().UtcDateTime;
        }
        await db.SaveChangesAsync(ct);
        return ServiceResult<bool>.Success(true);
    }
}
