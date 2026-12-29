using Dispatch.Application.SendInstruction;
using Dispatch.Functions.Errors;
using Microsoft.Azure.Functions.Worker;

namespace Dispatch.Functions.SendInstruction;

/// <summary>The workflow's step that saves what a company answered.</summary>
public sealed class RecordAnswerActivity(RecordAnswerHandler handler)
{
    /// <summary>Safe to run twice.</summary>
    [Function(nameof(RecordAnswerActivity))]
    public Task Run(
        [ActivityTrigger] ReceivedAnswer received, FunctionContext context, CancellationToken cancellationToken)
    {
        context.SetEventId(received.EventId);
        return handler.Handle(received, cancellationToken);
    }
}
