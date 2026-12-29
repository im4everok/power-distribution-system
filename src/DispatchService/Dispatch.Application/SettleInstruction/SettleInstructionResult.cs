using Dispatch.Domain.Dispatches;

namespace Dispatch.Application.SettleInstruction;

/// <summary>What became of the operator's decision. It is always one of the records inside.</summary>
public abstract record SettleInstructionResult
{
    private SettleInstructionResult()
    {
    }

    /// <summary>The workflow has the decision, and saves it unless something else settles the instruction first.</summary>
    public sealed record Received(string EventId, Guid InstructionId) : SettleInstructionResult;

    /// <summary>Something in the decision is wrong.</summary>
    public sealed record Invalid(IReadOnlyDictionary<string, string[]> Errors) : SettleInstructionResult;

    /// <summary>No request can have this event ID.</summary>
    public sealed record RequestNotFound : SettleInstructionResult;

    /// <summary>No dispatch with this event ID has this instruction.</summary>
    public sealed record InstructionNotFound : SettleInstructionResult;

    /// <summary>The instruction isn't Unknown, so there is nothing to settle.</summary>
    public sealed record NotUnknown(InstructionStatus Status) : SettleInstructionResult;

    /// <summary>The workflow has stopped, so nothing can save the decision.</summary>
    public sealed record WorkflowStopped : SettleInstructionResult;
}
