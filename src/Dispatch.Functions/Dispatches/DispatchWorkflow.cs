using Dispatch.Domain.Dispatches;
using Microsoft.Azure.Functions.Worker;
using Microsoft.DurableTask;
using Microsoft.Extensions.Logging;

namespace Dispatch.Functions.Dispatches;

/// <summary>Handles one request from start to end. Its ID is the event ID.</summary>
public sealed class DispatchWorkflow
{
    // Waits 1, 2, 4 and 8 seconds between the attempts.
    private static readonly TaskOptions SaveRetries =
        TaskOptions.FromRetryPolicy(new RetryPolicy(5, TimeSpan.FromSeconds(1), backoffCoefficient: 2));

    /// <summary>Saves the dispatch. Contacting the companies comes next.</summary>
    [Function(nameof(DispatchWorkflow))]
    public static async Task Run([OrchestrationTrigger] TaskOrchestrationContext context, ReductionRequest request)
    {
        try
        {
            await context.CallActivityAsync(nameof(SaveDispatchActivity), request, SaveRetries);
        }
        catch (TaskFailedException exception)
        {
            ILogger logger = context.CreateReplaySafeLogger<DispatchWorkflow>();
            logger.LogError(exception, "Dispatch {EventId} could not be saved, and no more attempts are made", request.EventId);
            throw;
        }
    }
}
