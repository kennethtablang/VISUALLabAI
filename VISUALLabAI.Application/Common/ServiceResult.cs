namespace VISUALLabAI.Application.Common;

public enum ServiceError { None, NotFound, Forbidden, Invalid, Conflict }

/// <summary>Outcome of an application operation. <see cref="Message"/> is safe to show to users.</summary>
public sealed record ServiceResult<T>(T? Value, ServiceError Error = ServiceError.None, string? Message = null)
{
    public bool Ok => Error == ServiceError.None;

    public static ServiceResult<T> Success(T value) => new(value);
    public static ServiceResult<T> Fail(ServiceError error, string message) => new(default, error, message);

    /// <summary>Carries a failure over to another result type.</summary>
    public ServiceResult<TOut> Map<TOut>() => new(default, Error, Message);
}
