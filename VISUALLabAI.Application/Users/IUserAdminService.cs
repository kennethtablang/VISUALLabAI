using VISUALLabAI.Application.Common;

namespace VISUALLabAI.Application.Users;

/// <summary>User and role management for administrators (FR-ADM-03).</summary>
public interface IUserAdminService
{
    Task<UserPageDto> ListAsync(string? search, int page, int pageSize, CancellationToken ct);

    /// <param name="actingUserId">Administrators cannot remove their own Administrator role.</param>
    Task<ServiceResult<UserSummaryDto>> SetRolesAsync(int actingUserId, int userId, IReadOnlyList<string> roles, CancellationToken ct);

    /// <param name="actingUserId">Administrators cannot deactivate themselves.</param>
    Task<ServiceResult<UserSummaryDto>> SetActiveAsync(int actingUserId, int userId, bool isActive, CancellationToken ct);
}
