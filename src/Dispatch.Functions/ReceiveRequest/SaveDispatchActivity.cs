using Dispatch.Application.ReceiveRequest;
using Dispatch.Domain.Dispatches;
using Dispatch.Functions.Errors;
using Microsoft.Azure.Functions.Worker;

namespace Dispatch.Functions.ReceiveRequest;

/// <summary>The workflow's step that saves a new dispatch.</summary>
public sealed class SaveDispatchActivity(SaveDispatchHandler handler)
{
    /// <summary>Safe to run twice.</summary>
    [Function(nameof(SaveDispatchActivity))]
    public Task Run(
        [ActivityTrigger] ReductionRequest request, FunctionContext context, CancellationToken cancellationToken)
    {
        context.SetEventId(request.EventId);
        return handler.Handle(request, cancellationToken);
    }
}
