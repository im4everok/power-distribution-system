using Microsoft.AspNetCore.Diagnostics;

namespace Dispatch.Api.Errors;

/// <summary>Logs an unexpected error in full, and tells the caller nothing about it.</summary>
internal sealed class UnexpectedErrorHandler(ILogger<UnexpectedErrorHandler> logger) : IExceptionHandler
{
    /// <inheritdoc/>
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        logger.LogError(
            exception,
            "Unexpected error in {EndpointName} for event {EventId}",
            GetEndpointName(httpContext),
            httpContext.GetEventId());

        await Results
            .Problem(
                "Something went wrong on our side. It is safe to try again with the same eventId.",
                statusCode: StatusCodes.Status500InternalServerError)
            .ExecuteAsync(httpContext);
        return true;
    }

    // ASP.NET Core clears the endpoint of the call after an error, and keeps it here.
    private static string? GetEndpointName(HttpContext httpContext) =>
        httpContext.Features.Get<IExceptionHandlerFeature>()?.Endpoint?
            .Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName;
}
