using Dispatch.Application.Abstractions;
using Dispatch.Domain.Dispatches;

namespace Dispatch.Application.GetDispatch;

/// <summary>Tells what became of a request.</summary>
public sealed class GetDispatchHandler(IDispatchStore store, IWorkflowEngine workflows)
{
    /// <summary>Returns the saved dispatch. When there is none, the workflow engine knows whether one is still coming.</summary>
    public async Task<GetDispatchResult> Handle(string eventId, CancellationToken cancellationToken)
    {
        if (!ReductionRequest.IsValidEventId(eventId))
        {
            return new GetDispatchResult.NotFound();
        }

        ReductionDispatch? dispatch = await store.Find(eventId, cancellationToken);
        if (dispatch is not null)
        {
            return new GetDispatchResult.Found(dispatch);
        }

        return await workflows.FindState(eventId, cancellationToken) switch
        {
            WorkflowState.NotFound => new GetDispatchResult.NotFound(),
            WorkflowState.Failed => new GetDispatchResult.NeverSaved(eventId),
            _ => new GetDispatchResult.NotSavedYet(eventId),
        };
    }
}
