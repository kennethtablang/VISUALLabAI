using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace VISUALLabAI.Server;

/// <summary>
/// NFR-SEC-03 for an API-only app: every POST/PUT/PATCH/DELETE must carry the X-XSRF-TOKEN header,
/// unless the action opts out with [IgnoreAntiforgeryToken]. (MVC's AutoValidateAntiforgeryToken filter
/// needs the Razor view services, which this API does not register.)
/// </summary>
public sealed class AntiforgeryFilter(IAntiforgery antiforgery) : IAsyncAuthorizationFilter
{
    /// <summary>ProblemDetails.type the client recognizes to refresh its token and retry once.</summary>
    public const string ProblemType = "urn:visualab:antiforgery";

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var http = context.HttpContext;
        var method = http.Request.Method;
        if (HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method) || HttpMethods.IsTrace(method))
            return;

        if (http.GetEndpoint()?.Metadata.GetMetadata<IAntiforgeryMetadata>() is { RequiresValidation: false })
            return;

        try
        {
            await antiforgery.ValidateRequestAsync(http);
        }
        catch (AntiforgeryValidationException)
        {
            context.Result = new ObjectResult(new ProblemDetails
            {
                Type = ProblemType,
                Title = "Your session token expired. Please try again.",
                Status = StatusCodes.Status400BadRequest,
            }) { StatusCode = StatusCodes.Status400BadRequest };
        }
    }
}
