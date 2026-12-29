namespace Dispatch.Api.Http;

/// <summary>Answers that say why a call changed nothing.</summary>
internal static class Problems
{
    /// <summary>409: the call doesn't fit with what already happened.</summary>
    public static IResult Conflict(string detail) => Results.Problem(detail, statusCode: StatusCodes.Status409Conflict);

    /// <summary>404: there is nothing with this ID.</summary>
    public static IResult NotFound(string detail) => Results.Problem(detail, statusCode: StatusCodes.Status404NotFound);

    /// <summary>404: no request has this event ID.</summary>
    public static IResult RequestNotFound() => NotFound("No request with this eventId was received.");
}
