using Microsoft.AspNetCore.Mvc;
using VISUALLabAI.Application.Common;

namespace VISUALLabAI.Server;

public static class ServiceResultExtensions
{
    /// <summary>Maps a service outcome to 200 / 400 / 403 / 404 / 409 with a ProblemDetails title the UI can show.</summary>
    public static ActionResult<T> ToActionResult<T>(this ControllerBase c, ServiceResult<T> r) => r.Error switch
    {
        ServiceError.None => r.Value!,
        ServiceError.NotFound => c.Problem(title: r.Message, statusCode: StatusCodes.Status404NotFound),
        ServiceError.Forbidden => c.Problem(title: r.Message, statusCode: StatusCodes.Status403Forbidden),
        ServiceError.Conflict => c.Problem(title: r.Message, statusCode: StatusCodes.Status409Conflict),
        _ => c.Problem(title: r.Message, statusCode: StatusCodes.Status400BadRequest),
    };
}
