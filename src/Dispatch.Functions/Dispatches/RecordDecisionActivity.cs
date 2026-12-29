using Dispatch.Domain.Dispatches;
using Dispatch.Functions.Errors;
using Dispatch.Infrastructure.Database;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace Dispatch.Functions.Dispatches;

/// <summary>Saves what the operator decided about an instruction, together with what that means for the dispatch.</summary>
public sealed class RecordDecisionActivity(
    DispatchDbContext database, TimeProvider clock, ILogger<RecordDecisionActivity> logger)
{
    /// <summary>Saves the decision. It is safe to run twice: the second time changes nothing.</summary>
    [Function(nameof(RecordDecisionActivity))]
    public async Task Run(
        [ActivityTrigger] ReceivedDecision received, FunctionContext context, CancellationToken cancellationToken)
    {
        context.SetEventId(received.EventId);
        ReductionDispatch dispatch = await database.LoadForChange(received.EventId, cancellationToken);

        if (!dispatch.RecordDecision(received.InstructionId, received.Decision, clock.GetUtcNow()))
        {
            logger.LogInformation(
                "The decision about instruction {InstructionId} for event {EventId} was already saved by an earlier run",
                received.InstructionId,
                received.EventId);
            return;
        }

        // The name and the reason are only in the history: what users submit doesn't belong in the log.
        await database.SaveChangesAsync(cancellationToken);
        logger.LogInformation(
            "The operator settled instruction {InstructionId} as {Outcome}. Dispatch {EventId} is {Status}, with " +
            "{ConfirmedMw} of {AmountMw} MW confirmed",
            received.InstructionId,
            received.Decision.Outcome,
            dispatch.EventId,
            dispatch.Status,
            dispatch.ConfirmedMw,
            dispatch.AmountMw);
    }
}
