using Microsoft.AspNetCore.Mvc;
using VISUALLabAI.Application.Catalog;

namespace VISUALLabAI.Server.Controllers;

[ApiController]
[Route("api/topics")]
public class TopicsController(ICatalogQueries catalog) : ControllerBase
{
    [HttpGet("{subjectSlug}/{topicSlug}")]
    public async Task<ActionResult<TopicDetailDto>> Get(string subjectSlug, string topicSlug, CancellationToken ct)
    {
        var topic = await catalog.GetTopicAsync(subjectSlug, topicSlug, User.CanSeeDrafts(), ct);
        return topic is null ? NotFound() : topic;
    }
}
