using Dispatch.Application.Abstractions;
using Dispatch.Domain.Dispatches;

namespace Dispatch.UnitTests.Fakes;

/// <summary>Remembers what was started and sent. Like the real engine, it refuses an ID that was used before.</summary>
internal sealed class FakeWorkflowEngine : IWorkflowEngine
{
    /// <summary>The requests whose workflow was started.</summary>
    public List<ReductionRequest> Started { get; } = [];

    /// <summary>The decisions that a workflow received.</summary>
    public List<(string EventId, Guid InstructionId, OperatorDecision Decision)> Decisions { get; } = [];

    /// <summary>What <see cref="FindState"/> answers.</summary>
    public WorkflowState State { get; init; } = WorkflowState.NotFound;

    /// <summary>Whether the workflow can't receive a decision any more.</summary>
    public bool HasStopped { get; init; }

    public Task<bool> Start(ReductionRequest request, CancellationToken cancellationToken)
    {
        if (Started.Exists(earlier => earlier.EventId == request.EventId))
        {
            return Task.FromResult(false);
        }

        Started.Add(request);
        return Task.FromResult(true);
    }

    public Task<WorkflowState> FindState(string eventId, CancellationToken cancellationToken) => Task.FromResult(State);

    public Task<bool> SendOperatorDecision(
        string eventId, Guid instructionId, OperatorDecision decision, CancellationToken cancellationToken)
    {
        if (!HasStopped)
        {
            Decisions.Add((eventId, instructionId, decision));
        }

        return Task.FromResult(!HasStopped);
    }
}
