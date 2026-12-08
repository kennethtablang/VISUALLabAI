using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VISUALLabAI.Application.Ai;
using VISUALLabAI.Domain;

namespace VISUALLabAI.Server.Controllers;

/// <summary>
/// AI Tutor endpoints (SRS §6.3): AI-01 explain, AI-02 chat (streamed, GW-13), the model picker (AI-11),
/// quota (GW-07) and feedback (AI-R5). Everything goes through the AI Gateway.
/// </summary>
[ApiController]
[Authorize]
[Route("api/ai")]
[EnableRateLimiting("ai")]
public class AiController(IAiService ai, ITutorService tutor, IAiStatusService status) : ControllerBase
{
    public const string ProblemQuota = "urn:visualab:ai-quota";
    public const string ProblemBusy = "urn:visualab:ai-busy";
    public const string ProblemUnavailable = "urn:visualab:ai-unavailable";
    public const string ProblemNotice = "urn:visualab:ai-notice";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Availability, picker and quota. Guests learn only whether AI is available.</summary>
    [HttpGet("status")]
    [AllowAnonymous]
    [DisableRateLimiting]
    public Task<AiStatusDto> Status(CancellationToken ct) =>
        status.GetAsync(User.Identity?.IsAuthenticated == true ? User.UserId() : null, IsStaff, IsAdmin, ct);

    /// <summary>GET /api/ai/quota (SRS §6.3).</summary>
    [HttpGet("quota")]
    [DisableRateLimiting]
    public async Task<AiQuotaDto?> Quota(CancellationToken ct) => (await status.GetAsync(User.UserId(), IsStaff, IsAdmin, ct)).Quota;

    [HttpPut("preference")]
    public async Task<ActionResult<AiStatusDto>> Preference(AiPreferenceRequest req, CancellationToken ct) =>
        this.ToActionResult(await status.SetPreferenceAsync(User.UserId(), req.ModelId, IsStaff, IsAdmin, ct));

    /// <summary>The one-time AI usage notice was shown and accepted (GW-P3).</summary>
    [HttpPost("notice")]
    public async Task<IActionResult> AcceptNotice(CancellationToken ct)
    {
        await status.AcceptNoticeAsync(User.UserId(), ct);
        return NoContent();
    }

    [HttpPost("feedback")]
    public async Task<ActionResult<bool>> Feedback(AiFeedbackRequest req, CancellationToken ct) =>
        this.ToActionResult(await status.FeedbackAsync(User.UserId(), req, ct));

    /// <summary>AI-01 Explain This Step.</summary>
    [HttpPost("explain")]
    public async Task<ActionResult<AiAnswerDto>> Explain(TutorStepRequest req, CancellationToken ct)
    {
        var (caller, notice) = await CallerAsync(ct);
        if (notice is not null) return notice;

        var built = await tutor.BuildExplainAsync(req, caller, ct);
        if (!built.Ok) return this.ToActionResult(built.Map<AiAnswerDto>());

        var outcome = await ai.CompleteAsync(built.Value!, ct);
        return outcome.Result is { } r ? ToDto(r) : Failure(outcome);
    }

    /// <summary>
    /// AI-02 Ask About This Step, streamed as Server-Sent Events (GW-13):
    /// <c>event: delta</c> text pieces, then <c>event: done</c> with the answer's metadata,
    /// or <c>event: error</c> if it broke off. Failures before any text are normal ProblemDetails responses.
    /// </summary>
    [HttpPost("chat")]
    public async Task<IActionResult> Chat(TutorChatRequest req, CancellationToken ct)
    {
        var (caller, notice) = await CallerAsync(ct);
        if (notice is not null) return notice;

        var built = await tutor.BuildChatAsync(req, caller, ct);
        if (!built.Ok) return this.ToActionResult(built.Map<AiAnswerDto>()).Result!;

        await using var chunks = ai.StreamAsync(built.Value!, ct).GetAsyncEnumerator(ct);
        if (!await chunks.MoveNextAsync())
            return Failure(AiOutcome.Fail(AiFailure.Unavailable, "AI temporarily unavailable."));
        if (chunks.Current.Final is { Result: null } early)
            return Failure(early);

        Response.ContentType = "text/event-stream";
        Response.Headers.CacheControl = "no-cache";
        Response.Headers["X-Accel-Buffering"] = "no";
        HttpContext.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpResponseBodyFeature>()?.DisableBuffering();

        do
        {
            var chunk = chunks.Current;
            if (chunk.Delta is not null)
                await SendAsync("delta", new { t = chunk.Delta }, ct);
            else if (chunk.Final?.Result is { } done)
                await SendAsync("done", ToDto(done), ct);
            else if (chunk.Final is { } failed)
                await SendAsync("error", new { title = failed.Message }, ct);
        }
        while (await chunks.MoveNextAsync());

        return new EmptyResult();
    }

    // ------------------------------------------------------------------------------------------------

    private bool IsStaff => User.IsInRole(Roles.Instructor) || User.IsInRole(Roles.Administrator);
    private bool IsAdmin => User.IsInRole(Roles.Administrator);

    private async Task<(AiCaller Caller, ActionResult? NoticeRequired)> CallerAsync(CancellationToken ct)
    {
        var (preferred, noticeAccepted) = await status.CallerInfoAsync(User.UserId(), ct);
        var caller = new AiCaller(User.UserId(), QuotaExempt: IsStaff, preferred);
        if (noticeAccepted) return (caller, null);
        return (caller, Problem(type: ProblemNotice, statusCode: StatusCodes.Status409Conflict,
            title: "Please read the AI usage notice first."));
    }

    private async Task SendAsync(string evt, object payload, CancellationToken ct)
    {
        await Response.WriteAsync($"event: {evt}\ndata: {JsonSerializer.Serialize(payload, Json)}\n\n", ct);
        await Response.Body.FlushAsync(ct);
    }

    private static AiAnswerDto ToDto(AiResult r) =>
        new(r.Text, r.ProviderName, r.ModelKey, r.FromCache, r.WasFallback, r.QuotaRemaining, r.CacheId);

    private ObjectResult Failure(AiOutcome o)
    {
        if (o.RetryAfterSeconds is { } s) Response.Headers.RetryAfter = s.ToString();
        return o.Failure switch
        {
            AiFailure.QuotaExceeded => Problem(type: ProblemQuota, title: o.Message, statusCode: StatusCodes.Status429TooManyRequests),
            AiFailure.Busy => Problem(type: ProblemBusy, title: o.Message, statusCode: StatusCodes.Status503ServiceUnavailable),
            _ => Problem(type: ProblemUnavailable, title: o.Message, statusCode: StatusCodes.Status503ServiceUnavailable),
        };
    }
}
