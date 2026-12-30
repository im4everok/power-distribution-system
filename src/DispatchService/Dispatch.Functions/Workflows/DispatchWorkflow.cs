using Dispatch.Application.ReceiveOperatorDecision;
using Dispatch.Application.SendInstruction;
using Dispatch.Domain.Dispatches;
using Dispatch.Functions.ReceiveOperatorDecision;
using Dispatch.Functions.ReceiveRequest;
using Dispatch.Functions.SendInstruction;
using Dispatch.Infrastructure.Workflows;
using Microsoft.Azure.Functions.Worker;
using Microsoft.DurableTask;
using Microsoft.Extensions.Logging;

namespace Dispatch.Functions.Workflows;

/// <summary>Handles one request from start to end. Its ID is the event ID.</summary>
public sealed class DispatchWorkflow
{
    private const string Company = "company-a";

    // Waits 1, 2, 4 and 8 seconds between the attempts. No company was contacted yet, so it can give up soon.
    private static readonly TaskOptions SaveRetries =
        TaskOptions.FromRetryPolicy(new RetryPolicy(5, TimeSpan.FromSeconds(1), backoffCoefficient: 2));

    // The company may be reducing already, so what it answered or the operator decided must not get lost.
    // Keeps trying for about an hour.
    private static readonly TaskOptions SaveAnswerRetries = TaskOptions.FromRetryPolicy(new RetryPolicy(
        60, TimeSpan.FromSeconds(1), backoffCoefficient: 2, maxRetryInterval: TimeSpan.FromMinutes(1)));

    // Four tries of at most 5 seconds and these waits take 27 seconds together. An instruction has 30 seconds to arrive.
    private static readonly TimeSpan[] ResendWaits =
        [TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4)];

    /// <summary>
    /// Saves the dispatch, sends one instruction until the company answers or the operator decides, and saves the result.
    /// </summary>
    [Function(WorkflowNames.Dispatch)]
    public static async Task Run([OrchestrationTrigger] TaskOrchestrationContext context, ReductionRequest request)
    {
        ILogger logger = context.CreateReplaySafeLogger<DispatchWorkflow>();

        // The engine gives the same ID when it runs this method again.
        var instruction = new InstructionToSend(
            request.EventId, context.NewGuid(), Company, request.AmountMw, request.StartTimeUtc, request.EndTimeUtc);

        try
        {
            await context.CallActivityAsync(nameof(SaveDispatchActivity), request, SaveRetries);
            await context.CallActivityAsync(nameof(RecordSentInstructionActivity), instruction, SaveRetries);

            CompanyAnswer answer = await SendUntilAnswered(context, instruction);
            if (answer.Status == InstructionStatus.Unknown)
            {
                logger.LogWarning(
                    "Dispatch {EventId} needs a person: instruction {InstructionId} to {Company} stays Unknown, " +
                    "isn't sent again, and waits for the operator's decision",
                    request.EventId,
                    instruction.InstructionId,
                    Company);

                await WaitForOperatorDecision(context, instruction);
            }
        }
        catch (TaskFailedException exception)
        {
            logger.LogError(
                exception,
                "Dispatch {EventId} stopped: {StepName} failed, and no more attempts are made",
                request.EventId,
                exception.TaskName);
            throw;
        }
    }

    private static async Task<CompanyAnswer> SendUntilAnswered(
        TaskOrchestrationContext context, InstructionToSend instruction)
    {
        CompanyAnswer answer = await SendOnce(context, instruction);

        foreach (TimeSpan wait in ResendWaits)
        {
            if (!answer.MayStillAnswer)
            {
                break;
            }

            // The engine remembers the timer, so a restart doesn't lose the wait.
            await context.CreateTimer(wait, CancellationToken.None);
            answer = await SendOnce(context, instruction);
        }

        return answer;
    }

    /// <summary>Saves the result before the next try, so that the operator sees Unknown while the workflow is waiting.</summary>
    private static async Task<CompanyAnswer> SendOnce(TaskOrchestrationContext context, InstructionToSend instruction)
    {
        CompanyAnswer answer =
            await context.CallActivityAsync<CompanyAnswer>(nameof(SendInstructionActivity), instruction);

        var received = new ReceivedAnswer(instruction.EventId, instruction.InstructionId, answer);
        await context.CallActivityAsync(nameof(RecordAnswerActivity), received, SaveAnswerRetries);
        return answer;
    }

    /// <summary>
    /// Has no time limit. The engine remembers the wait after a restart, and keeps a decision that arrived before it.
    /// </summary>
    private static async Task WaitForOperatorDecision(TaskOrchestrationContext context, InstructionToSend instruction)
    {
        string eventName = WorkflowNames.GetOperatorDecisionEventName(instruction.InstructionId);
        OperatorDecision decision = await context.WaitForExternalEvent<OperatorDecision>(eventName);

        var received = new ReceivedOperatorDecision(instruction.EventId, instruction.InstructionId, decision);
        await context.CallActivityAsync(nameof(RecordOperatorDecisionActivity), received, SaveAnswerRetries);
    }
}
