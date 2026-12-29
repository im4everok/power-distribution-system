using Dispatch.Domain.Dispatches;
using Dispatch.Functions.Companies;
using Microsoft.Azure.Functions.Worker;
using Microsoft.DurableTask;
using Microsoft.Extensions.Logging;

namespace Dispatch.Functions.Dispatches;

/// <summary>Handles one request from start to end. Its ID is the event ID.</summary>
public sealed class DispatchWorkflow
{
    private const string Company = "company-a";

    // Waits 1, 2, 4 and 8 seconds between the attempts. No company was contacted yet, so it can give up soon.
    private static readonly TaskOptions SaveRetries =
        TaskOptions.FromRetryPolicy(new RetryPolicy(5, TimeSpan.FromSeconds(1), backoffCoefficient: 2));

    // The company may be reducing already, so its answer must not get lost: keeps trying for about an hour.
    private static readonly TaskOptions SaveAnswerRetries = TaskOptions.FromRetryPolicy(new RetryPolicy(
        60, TimeSpan.FromSeconds(1), backoffCoefficient: 2, maxRetryInterval: TimeSpan.FromMinutes(1)));

    /// <summary>Saves the dispatch, sends one instruction and saves the answer.</summary>
    [Function(nameof(DispatchWorkflow))]
    public static async Task Run([OrchestrationTrigger] TaskOrchestrationContext context, ReductionRequest request)
    {
        // The engine gives the same ID when it runs this method again.
        var instruction = new InstructionToSend(
            request.EventId, context.NewGuid(), Company, request.AmountMw, request.StartTimeUtc, request.EndTimeUtc);

        try
        {
            await context.CallActivityAsync(nameof(SaveDispatchActivity), request, SaveRetries);
            await context.CallActivityAsync(nameof(RecordSentInstructionActivity), instruction, SaveRetries);

            CompanyAnswer answer =
                await context.CallActivityAsync<CompanyAnswer>(nameof(SendInstructionActivity), instruction);

            var received = new ReceivedAnswer(request.EventId, instruction.InstructionId, answer);
            await context.CallActivityAsync(nameof(RecordAnswerActivity), received, SaveAnswerRetries);
        }
        catch (TaskFailedException exception)
        {
            ILogger logger = context.CreateReplaySafeLogger<DispatchWorkflow>();
            logger.LogError(
                exception,
                "Dispatch {EventId} stopped: {StepName} failed, and no more attempts are made",
                request.EventId,
                exception.TaskName);
            throw;
        }
    }
}
