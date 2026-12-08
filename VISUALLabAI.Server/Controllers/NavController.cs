using Microsoft.AspNetCore.Mvc;
using VISUALLabAI.Application.Catalog;

namespace VISUALLabAI.Server.Controllers;

[ApiController]
[Route("api/nav")]
public class NavController(ICatalogQueries catalog) : ControllerBase
{
    /// <summary>Sidebar tree: Subject → Topic Group → Topic (FR-NAV-01/02).</summary>
    [HttpGet("tree")]
    public Task<NavTreeDto> Tree(CancellationToken ct) =>
        catalog.GetNavTreeAsync(includeDrafts: User.CanSeeDrafts(), ct);
}
