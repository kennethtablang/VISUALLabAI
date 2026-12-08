using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VISUALLabAI.Application.Users;
using VISUALLabAI.Domain;

namespace VISUALLabAI.Server.Controllers;

/// <summary>Users &amp; roles (FR-ADM-03). Administrators only (NFR-SEC-02).</summary>
[ApiController]
[Authorize(Roles = Roles.Administrator)]
[Route("api/admin/users")]
public class AdminUsersController(IUserAdminService admin) : ControllerBase
{
    [HttpGet]
    public Task<UserPageDto> List([FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 50,
        CancellationToken ct = default) =>
        admin.ListAsync(search, page, pageSize, ct);

    [HttpPut("{id:int}/roles")]
    public async Task<ActionResult<UserSummaryDto>> SetRoles(int id, SetRolesRequest request, CancellationToken ct) =>
        this.ToActionResult(await admin.SetRolesAsync(User.UserId(), id, request.Roles, ct));

    [HttpPut("{id:int}/active")]
    public async Task<ActionResult<UserSummaryDto>> SetActive(int id, SetActiveRequest request, CancellationToken ct) =>
        this.ToActionResult(await admin.SetActiveAsync(User.UserId(), id, request.IsActive, ct));
}
