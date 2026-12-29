using Dispatch.Application.SettleInstruction;
using Dispatch.Functions.Errors;
using Microsoft.Azure.Functions.Worker;

namespace Dispatch.Functions.SettleInstruction;

/// <summary>The workflow's step that saves what the operator decided.</summary>
public sealed class RecordDecisionActivity(RecordDecisionHandler handler)
{
    /// <summary>Safe to run twice.</summary>
    [Function(nameof(RecordDecisionActivity))]
    public Task Run(
        [ActivityTrigger] ReceivedDecision received, FunctionContext context, CancellationToken cancellationToken)
    {
        context.SetEventId(received.EventId);
        return handler.Handle(received, cancellationToken);
    }
}
