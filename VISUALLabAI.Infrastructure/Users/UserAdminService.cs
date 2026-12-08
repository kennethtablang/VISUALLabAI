using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VISUALLabAI.Application.Common;
using VISUALLabAI.Application.Users;
using VISUALLabAI.Domain;
using VISUALLabAI.Infrastructure.Identity;
using VISUALLabAI.Infrastructure.Persistence;

namespace VISUALLabAI.Infrastructure.Users;

public sealed class UserAdminService(VisuaLabDbContext db, UserManager<AppUser> users) : IUserAdminService
{
    public async Task<UserPageDto> ListAsync(string? search, int page, int pageSize, CancellationToken ct)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = db.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            query = query.Where(u => u.FullName.Contains(s) || u.Email!.Contains(s) || (u.StudentNo != null && u.StudentNo.Contains(s)));
        }

        var total = await query.CountAsync(ct);
        var rows = await query
            .OrderBy(u => u.FullName)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(u => new
            {
                u.Id, u.FullName, u.Email, u.StudentNo, u.IsActive, u.CreatedAt,
                Roles = (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id
                         where ur.UserId == u.Id select r.Name!).ToList(),
            })
            .ToListAsync(ct);

        return new UserPageDto(
            rows.Select(r => new UserSummaryDto(r.Id, r.FullName, r.Email!, r.StudentNo, SortRoles(r.Roles), r.IsActive, r.CreatedAt)).ToList(),
            total, page, pageSize);
    }

    public async Task<ServiceResult<UserSummaryDto>> SetRolesAsync(int actingUserId, int userId, IReadOnlyList<string> roles, CancellationToken ct)
    {
        var wanted = roles.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var unknown = wanted.Where(r => !Roles.All.Contains(r)).ToList();
        if (unknown.Count > 0) return Fail(ServiceError.Invalid, $"Unknown role: {string.Join(", ", unknown)}.");
        if (wanted.Count == 0) return Fail(ServiceError.Invalid, "A user needs at least one role.");

        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null) return Fail(ServiceError.NotFound, "User not found.");

        // Canonical casing from Roles.All.
        wanted = Roles.All.Where(r => wanted.Contains(r, StringComparer.OrdinalIgnoreCase)).ToList();

        if (userId == actingUserId && !wanted.Contains(Roles.Administrator))
            return Fail(ServiceError.Invalid, "You can’t remove your own Administrator role.");

        var current = await users.GetRolesAsync(user);
        var add = wanted.Except(current).ToList();
        var remove = current.Except(wanted).ToList();
        if (add.Count > 0) Check(await users.AddToRolesAsync(user, add));
        if (remove.Count > 0) Check(await users.RemoveFromRolesAsync(user, remove));
        if (add.Count > 0 || remove.Count > 0) await users.UpdateSecurityStampAsync(user); // refresh their cookie claims

        return ServiceResult<UserSummaryDto>.Success(ToDto(user, wanted));
    }

    public async Task<ServiceResult<UserSummaryDto>> SetActiveAsync(int actingUserId, int userId, bool isActive, CancellationToken ct)
    {
        if (userId == actingUserId && !isActive)
            return Fail(ServiceError.Invalid, "You can’t deactivate your own account.");

        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null) return Fail(ServiceError.NotFound, "User not found.");

        if (user.IsActive != isActive)
        {
            user.IsActive = isActive;
            Check(await users.UpdateAsync(user));
            if (!isActive) await users.UpdateSecurityStampAsync(user); // signs them out everywhere
        }

        return ServiceResult<UserSummaryDto>.Success(ToDto(user, SortRoles(await users.GetRolesAsync(user))));
    }

    private static IReadOnlyList<string> SortRoles(IEnumerable<string> roles) =>
        Roles.All.Where(roles.Contains).ToList();

    private static UserSummaryDto ToDto(AppUser u, IReadOnlyList<string> roles) =>
        new(u.Id, u.FullName, u.Email!, u.StudentNo, roles, u.IsActive, u.CreatedAt);

    private static ServiceResult<UserSummaryDto> Fail(ServiceError e, string m) => ServiceResult<UserSummaryDto>.Fail(e, m);

    private static void Check(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException(string.Join(" ", result.Errors.Select(e => e.Description)));
    }
}
