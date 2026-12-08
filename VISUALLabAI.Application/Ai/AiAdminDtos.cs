using VISUALLabAI.Application.Common;

namespace VISUALLabAI.Application.Ai;

// ---- AI Tutor panel (AI-11, GW-07, GW-10) ----

/// <param name="Status">"available", "low", "offline", "exhausted", "no-key" or "disabled".</param>
public sealed record AiPickerModelDto(int Id, string DisplayName, string Status, bool Available);

public sealed record AiPickerProviderDto(string Name, string Status, string? QuotaText, IReadOnlyList<AiPickerModelDto> Models);

public sealed record AiQuotaDto(int Used, int Limit, int Remaining);

public sealed record AiStatusDto(
    bool Available,
    bool SignedIn,
    bool CanChooseModel,
    int? SelectedModelId,
    AiQuotaDto? Quota,
    IReadOnlyList<AiPickerProviderDto> Providers,
    bool NoticeAccepted,
    bool CanManage);

public interface IAiStatusService
{
    Task<AiStatusDto> GetAsync(int? userId, bool isStaff, bool isAdmin, CancellationToken ct);
    /// <summary>The user's model choice and whether they have seen the AI usage notice (GW-P3).</summary>
    Task<(int? PreferredModelId, bool NoticeAccepted)> CallerInfoAsync(int userId, CancellationToken ct);
    Task<ServiceResult<AiStatusDto>> SetPreferenceAsync(int userId, int? modelId, bool isStaff, bool isAdmin, CancellationToken ct);
    Task AcceptNoticeAsync(int userId, CancellationToken ct);
    Task<ServiceResult<bool>> FeedbackAsync(int userId, AiFeedbackRequest req, CancellationToken ct);
}

// ---- Settings → AI Providers (FR-ADM-04, GW-17..19) ----

public sealed record AiSettingsDto(
    string RoutingMode,
    int? FixedModelId,
    int? ChatModelId,
    int? NarrationModelId,
    int? CommandsModelId,
    int? QuizDraftModelId,
    bool FallbackOnRateLimit,
    bool UseCacheFirst,
    bool UseLocalWhenOffline,
    bool StudentsMayChooseModel,
    int DailyStudentLimit,
    int MaxQueueWaitSeconds);

public sealed record AiModelAdminDto(
    int Id,
    string ModelKey,
    string DisplayName,
    IReadOnlyList<string> Roles,
    int RpmLimit,
    int? RpdLimit,
    int MaxOutputTokens,
    bool IsEnabled,
    bool StudentSelectable,
    int UsedToday,
    string Status);

public sealed record AiProviderAdminDto(
    int Id,
    string Name,
    string ApiStyle,
    string BaseUrl,
    string? ApiKeySecretRef,
    bool KeyConfigured,
    int Priority,
    string ResetTimeZone,
    string? ResetsAt,
    bool IsLocal,
    bool IsEnabled,
    string Status,
    string? LastError,
    IReadOnlyList<AiModelAdminDto> Models);

public sealed record AiTodayStatsDto(int Requests, int FromCachePercent, int Fallbacks, int RateLimited);

public sealed record AiSourceCountDto(string Source, int Count);

public sealed record AiAdminOverviewDto(
    AiSettingsDto Settings,
    IReadOnlyList<AiProviderAdminDto> Providers,
    AiTodayStatsDto Today,
    IReadOnlyList<AiSourceCountDto> BySource,
    IReadOnlyList<string> FeatureRoles);

public sealed record AiProviderEditRequest(
    string Name,
    string BaseUrl,
    string? ApiKeySecretRef,
    string? ResetTimeZone,
    bool IsLocal,
    bool IsEnabled);

public sealed record AiModelEditRequest(
    string ModelKey,
    string? DisplayName,
    IReadOnlyList<string>? Roles,
    int RpmLimit,
    int? RpdLimit,
    int MaxOutputTokens,
    bool IsEnabled,
    bool StudentSelectable);

public sealed record AiMoveRequest(int Direction);

public sealed record AiTestResultDto(bool Ok, string Message, int? LatencyMs);

public interface IAiAdminService
{
    Task<AiAdminOverviewDto> GetOverviewAsync(CancellationToken ct);
    Task<ServiceResult<AiAdminOverviewDto>> UpdateSettingsAsync(AiSettingsDto dto, CancellationToken ct);
    Task<ServiceResult<AiAdminOverviewDto>> CreateProviderAsync(AiProviderEditRequest req, CancellationToken ct);
    Task<ServiceResult<AiAdminOverviewDto>> UpdateProviderAsync(int id, AiProviderEditRequest req, CancellationToken ct);
    Task<ServiceResult<AiAdminOverviewDto>> DeleteProviderAsync(int id, CancellationToken ct);
    Task<ServiceResult<AiAdminOverviewDto>> MoveProviderAsync(int id, int direction, CancellationToken ct);
    Task<ServiceResult<AiAdminOverviewDto>> CreateModelAsync(int providerId, AiModelEditRequest req, CancellationToken ct);
    Task<ServiceResult<AiAdminOverviewDto>> UpdateModelAsync(int id, AiModelEditRequest req, CancellationToken ct);
    Task<ServiceResult<AiAdminOverviewDto>> DeleteModelAsync(int id, CancellationToken ct);
    Task<ServiceResult<AiTestResultDto>> TestProviderAsync(int id, int actingUserId, CancellationToken ct);
}
