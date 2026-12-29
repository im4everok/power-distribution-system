using Dispatch.Domain.Dispatches;
using Dispatch.Functions.Errors;
using Dispatch.Infrastructure.Database;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace Dispatch.Functions.Dispatches;

/// <summary>Saves what a company answered, together with what that means for the dispatch.</summary>
public sealed class RecordAnswerActivity(
    DispatchDbContext database, TimeProvider clock, ILogger<RecordAnswerActivity> logger)
{
    /// <summary>Saves the answer. It is safe to run twice: the second time changes nothing.</summary>
    [Function(nameof(RecordAnswerActivity))]
    public async Task Run(
        [ActivityTrigger] ReceivedAnswer received, FunctionContext context, CancellationToken cancellationToken)
    {
        context.SetEventId(received.EventId);
        ReductionDispatch dispatch = await database.LoadForChange(received.EventId, cancellationToken);

        if (!dispatch.RecordAnswer(received.InstructionId, received.Answer, clock.GetUtcNow()))
        {
            logger.LogInformation(
                "Nothing new to save about instruction {InstructionId} for event {EventId}: it is already {Status}",
                received.InstructionId,
                received.EventId,
                received.Answer.Status);
            return;
        }

        // One call is one transaction, so the instruction and the dispatch can't contradict each other.
        await database.SaveChangesAsync(cancellationToken);
        logger.LogInformation(
            "Dispatch {EventId} is {Status}, with {ConfirmedMw} of {AmountMw} MW confirmed",
            dispatch.EventId,
            dispatch.Status,
            dispatch.ConfirmedMw,
            dispatch.AmountMw);
    }
}
