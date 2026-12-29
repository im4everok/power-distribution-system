using Dispatch.Application.Abstractions;
using Dispatch.Domain.Dispatches;

namespace Dispatch.Application.ReceiveRequest;

/// <summary>Takes a new request, however it arrives.</summary>
public sealed class ReceiveRequestHandler(IWorkflowEngine workflows, TimeProvider clock)
{
    /// <summary>
    /// Checks the request and starts its workflow. That is the only write, so a crash can't leave half a request.
    /// </summary>
    public async Task<ReceiveRequestResult> Handle(RequestInput input, CancellationToken cancellationToken)
    {
        Dictionary<string, string[]> errors = input.Validate();
        if (errors.Count > 0)
        {
            return new ReceiveRequestResult.Invalid(errors);
        }

        ReductionRequest request = input.ToRequest(clock.GetUtcNow());
        bool isStarted = await workflows.Start(request, cancellationToken);

        return isStarted
            ? new ReceiveRequestResult.Received(request.EventId)
            : new ReceiveRequestResult.AlreadyReceived(request.EventId);
    }
}
