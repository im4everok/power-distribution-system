using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Middleware;
using Microsoft.Extensions.Logging;

namespace Dispatch.Functions.Errors;

/// <summary>Runs around every function, and logs an unexpected error in full.</summary>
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

            // The workflow or Service Bus has to know, so that it can try again.
            throw;
        }
    }
}
