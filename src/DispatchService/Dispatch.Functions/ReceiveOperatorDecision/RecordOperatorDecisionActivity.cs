using Dispatch.Application.ReceiveOperatorDecision;
using Dispatch.Functions.Errors;
using Microsoft.Azure.Functions.Worker;

namespace Dispatch.Functions.ReceiveOperatorDecision;

/// <summary>The workflow's step that saves what the operator decided.</summary>
public sealed class RecordOperatorDecisionActivity(RecordOperatorDecisionHandler handler)
{
    /// <summary>Safe to run twice.</summary>
    [Function(nameof(RecordOperatorDecisionActivity))]
    public Task Run(
        [ActivityTrigger] ReceivedOperatorDecision received, FunctionContext context, CancellationToken cancellationToken)
    {
        context.SetEventId(received.EventId);
        return handler.Handle(received, cancellationToken);
    }
}
