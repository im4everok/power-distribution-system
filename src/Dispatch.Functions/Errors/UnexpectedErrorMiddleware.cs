using Microsoft.AspNetCore.Http;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Middleware;
using Microsoft.Extensions.Logging;

namespace Dispatch.Functions.Errors;

/// <summary>Runs around every function. Logs an unexpected error in full, and tells an HTTP caller nothing about it.</summary>
internal sealed class UnexpectedErrorMiddleware(ILogger<UnexpectedErrorMiddleware> logger) : IFunctionsWorkerMiddleware
{
    /// <inheritdoc/>
    public async Task Invoke(FunctionContext context, FunctionExecutionDelegate next)
    {
        try
        {
            await next(context);
        }
        catch (Exception exception) when (!context.CancellationToken.IsCancellationRequested)
        {
            logger.LogError(
                exception,
                "Unexpected error in {FunctionName} for event {EventId}",
                context.FunctionDefinition.Name,
                context.GetEventId());

            if (context.GetHttpContext() is null)
            {
                // Not an HTTP call, but a step of a workflow: the workflow has to know, so that it can try again.
                throw;
            }

            context.GetInvocationResult().Value = Results.Problem(
                "Something went wrong on our side. It is safe to try again with the same eventId.",
                statusCode: StatusCodes.Status500InternalServerError);
        }
    }
}
