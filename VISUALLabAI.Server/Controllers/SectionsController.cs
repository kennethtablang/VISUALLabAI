using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VISUALLabAI.Application.Classes;
using VISUALLabAI.Domain;

namespace VISUALLabAI.Server.Controllers;

public sealed record MySectionsDto(IReadOnlyList<SectionDto> Teaching, IReadOnlyList<SectionDto> Enrolled);

/// <summary>Class sections (FR-INS-01) and joining with a code (FR-AUTH-03).</summary>
[ApiController]
[Authorize]
[Route("api/sections")]
public class SectionsController(ISectionService sections) : ControllerBase
{
    [HttpGet]
    public async Task<MySectionsDto> Mine(CancellationToken ct)
    {
        var caller = User.ToCaller();
        var teaching = caller.IsInstructor || caller.IsAdmin ? await sections.TeachingAsync(caller, ct) : [];
        return new MySectionsDto(teaching, await sections.EnrolledAsync(caller.UserId, ct));
    }

    [HttpPost]
    [Authorize(Roles = Roles.InstructorOrAdmin)]
    public async Task<ActionResult<SectionDto>> Create(CreateSectionRequest request, CancellationToken ct) =>
        this.ToActionResult(await sections.CreateAsync(User.ToCaller(), request, ct));

    [HttpPost("{id:int}/join-code")]
    [Authorize(Roles = Roles.InstructorOrAdmin)]
    public async Task<ActionResult<SectionDto>> RegenerateCode(int id, CancellationToken ct) =>
        this.ToActionResult(await sections.RegenerateCodeAsync(User.ToCaller(), id, ct));

    [HttpGet("{id:int}/roster")]
    [Authorize(Roles = Roles.InstructorOrAdmin)]
    public async Task<ActionResult<IReadOnlyList<RosterEntryDto>>> Roster(int id, CancellationToken ct) =>
        this.ToActionResult(await sections.RosterAsync(User.ToCaller(), id, ct));

    [HttpPost("join")]
    public async Task<ActionResult<SectionDto>> Join(JoinSectionRequest request, CancellationToken ct) =>
        this.ToActionResult(await sections.JoinAsync(User.UserId(), request.Code, ct));
}
