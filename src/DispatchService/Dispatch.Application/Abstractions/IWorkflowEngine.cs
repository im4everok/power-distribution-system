using Dispatch.Domain.Dispatches;

namespace Dispatch.Application.Abstractions;

/// <summary>Runs one workflow for each request, with the event ID as its ID. Every call gives up after some seconds.</summary>
public interface IWorkflowEngine
{
    /// <summary>
    /// Starts the workflow of a request. Returns <see langword="false"/> when its event ID was ever used before, also when that
    /// workflow has finished.
    /// </summary>
    Task<bool> Start(ReductionRequest request, CancellationToken cancellationToken);

    /// <summary>Tells what became of the workflow of a request.</summary>
    Task<WorkflowState> FindState(string eventId, CancellationToken cancellationToken);

    /// <summary>
    /// Brings the operator's decision to the workflow. Returns <see langword="false"/> when the workflow has stopped: it would
    /// never read the decision.
    /// </summary>
    Task<bool> SendOperatorDecision(
        string eventId, Guid instructionId, OperatorDecision decision, CancellationToken cancellationToken);
}
