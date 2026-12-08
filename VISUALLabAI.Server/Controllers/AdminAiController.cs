using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VISUALLabAI.Application.Ai;
using VISUALLabAI.Domain;

namespace VISUALLabAI.Server.Controllers;

/// <summary>Settings → AI Providers (FR-ADM-04, GW-17..19). Administrators only. Mutations return the fresh overview.</summary>
[ApiController]
[Authorize(Roles = Roles.Administrator)]
[Route("api/admin/ai")]
public class AdminAiController(IAiAdminService admin) : ControllerBase
{
    [HttpGet]
    public Task<AiAdminOverviewDto> Overview(CancellationToken ct) => admin.GetOverviewAsync(ct);

    [HttpPut("settings")]
    public async Task<ActionResult<AiAdminOverviewDto>> Settings(AiSettingsDto dto, CancellationToken ct) =>
        this.ToActionResult(await admin.UpdateSettingsAsync(dto, ct));

    [HttpPost("providers")]
    public async Task<ActionResult<AiAdminOverviewDto>> CreateProvider(AiProviderEditRequest req, CancellationToken ct) =>
        this.ToActionResult(await admin.CreateProviderAsync(req, ct));

    [HttpPut("providers/{id:int}")]
    public async Task<ActionResult<AiAdminOverviewDto>> UpdateProvider(int id, AiProviderEditRequest req, CancellationToken ct) =>
        this.ToActionResult(await admin.UpdateProviderAsync(id, req, ct));

    [HttpDelete("providers/{id:int}")]
    public async Task<ActionResult<AiAdminOverviewDto>> DeleteProvider(int id, CancellationToken ct) =>
        this.ToActionResult(await admin.DeleteProviderAsync(id, ct));

    [HttpPost("providers/{id:int}/move")]
    public async Task<ActionResult<AiAdminOverviewDto>> Move(int id, AiMoveRequest req, CancellationToken ct) =>
        this.ToActionResult(await admin.MoveProviderAsync(id, req.Direction, ct));

    [HttpPost("providers/{id:int}/test")]
    public async Task<ActionResult<AiTestResultDto>> Test(int id, CancellationToken ct) =>
        this.ToActionResult(await admin.TestProviderAsync(id, User.UserId(), ct));

    [HttpPost("providers/{id:int}/models")]
    public async Task<ActionResult<AiAdminOverviewDto>> CreateModel(int id, AiModelEditRequest req, CancellationToken ct) =>
        this.ToActionResult(await admin.CreateModelAsync(id, req, ct));

    [HttpPut("models/{id:int}")]
    public async Task<ActionResult<AiAdminOverviewDto>> UpdateModel(int id, AiModelEditRequest req, CancellationToken ct) =>
        this.ToActionResult(await admin.UpdateModelAsync(id, req, ct));

    [HttpDelete("models/{id:int}")]
    public async Task<ActionResult<AiAdminOverviewDto>> DeleteModel(int id, CancellationToken ct) =>
        this.ToActionResult(await admin.DeleteModelAsync(id, ct));
}
