using Dispatch.Application.Abstractions;
using Dispatch.Domain.Dispatches;
using Microsoft.Extensions.Logging;

namespace Dispatch.Application.SendInstruction;

/// <summary>Saves what a company answered, together with what that means for the dispatch.</summary>
public sealed class RecordAnswerHandler(IDispatchStore store, TimeProvider clock, ILogger<RecordAnswerHandler> logger)
{
    /// <summary>Saves the answer. It is safe to run twice: the second time changes nothing.</summary>
    public async Task Handle(ReceivedAnswer received, CancellationToken cancellationToken)
    {
        ReductionDispatch dispatch = await store.LoadForChange(received.EventId, cancellationToken);

        if (!dispatch.RecordAnswer(received.InstructionId, received.Answer, clock.GetUtcNow()))
        {
            logger.LogInformation(
                "Nothing new to save about instruction {InstructionId} for event {EventId}: it is already {Status}",
                received.InstructionId,
                received.EventId,
                received.Answer.Status);
            return;
        }

        await store.SaveChanges(cancellationToken);
        logger.LogInformation(
            "Dispatch {EventId} is {Status}, with {ConfirmedMw} of {AmountMw} MW confirmed",
            dispatch.EventId,
            dispatch.Status,
            dispatch.ConfirmedMw,
            dispatch.AmountMw);
    }
}
