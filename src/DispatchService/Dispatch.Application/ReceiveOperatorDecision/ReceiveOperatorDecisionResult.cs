using Dispatch.Domain.Dispatches;

namespace Dispatch.Application.ReceiveOperatorDecision;

/// <summary>What became of the operator's decision. It is always one of the records inside.</summary>
public abstract record ReceiveOperatorDecisionResult
{
    private ReceiveOperatorDecisionResult()
    {
    }

    /// <summary>The workflow has the decision, and saves it unless something else settles the instruction first.</summary>
    public sealed record Received(string EventId, Guid InstructionId) : ReceiveOperatorDecisionResult;

    /// <summary>Something in the decision is wrong.</summary>
    public sealed record Invalid(IReadOnlyDictionary<string, string[]> Errors) : ReceiveOperatorDecisionResult;

    /// <summary>No request can have this event ID.</summary>
    public sealed record RequestNotFound : ReceiveOperatorDecisionResult;

    /// <summary>No dispatch with this event ID has this instruction.</summary>
    public sealed record InstructionNotFound : ReceiveOperatorDecisionResult;

    /// <summary>The instruction isn't Unknown, so there is nothing to settle.</summary>
    public sealed record NotUnknown(InstructionStatus Status) : ReceiveOperatorDecisionResult;

    /// <summary>The workflow has stopped, so nothing can save the decision.</summary>
    public sealed record WorkflowStopped : ReceiveOperatorDecisionResult;
}
