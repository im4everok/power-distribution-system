using Dispatch.Application.Abstractions;
using Dispatch.Domain.Dispatches;
using Microsoft.Extensions.Logging;

namespace Dispatch.Application.ReceiveOperatorDecision;

/// <summary>Saves what the operator decided about an instruction, together with what that means for the dispatch.</summary>
public sealed class RecordOperatorDecisionHandler(
    IDispatchStore store, TimeProvider clock, ILogger<RecordOperatorDecisionHandler> logger)
{
    /// <summary>Saves the decision. It is safe to run twice: the second time changes nothing.</summary>
    public async Task Handle(ReceivedOperatorDecision received, CancellationToken cancellationToken)
    {
        ReductionDispatch dispatch = await store.LoadForChange(received.EventId, cancellationToken);

        if (!dispatch.RecordOperatorDecision(received.InstructionId, received.Decision, clock.GetUtcNow()))
        {
            logger.LogInformation(
                "The decision about instruction {InstructionId} for event {EventId} was already saved by an earlier run",
                received.InstructionId,
                received.EventId);
            return;
        }

        // The name and the reason are only in the history: what users submit doesn't belong in the log.
        await store.SaveChanges(cancellationToken);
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
