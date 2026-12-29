namespace Dispatch.Domain.Dispatches;

/// <summary>What the operator found out about an instruction that the company gave no usable answer to.</summary>
/// <param name="Outcome">Accepted or Rejected.</param>
/// <param name="ConfirmedMw">How much the company agreed to reduce. Zero unless it accepted.</param>
/// <param name="DecidedBy">The name of the operator.</param>
/// <param name="Reason">The explanation for the history.</param>
public sealed record OperatorDecision(InstructionStatus Outcome, decimal ConfirmedMw, string DecidedBy, string Reason)
{
    /// <summary>The company did agree to reduce this much.</summary>
    public static OperatorDecision Accept(decimal confirmedMw, string decidedBy, string reason) =>
        new(InstructionStatus.Accepted, confirmedMw, decidedBy, reason);

    /// <summary>The company didn't agree to reduce anything.</summary>
    public static OperatorDecision Reject(string decidedBy, string reason) =>
        new(InstructionStatus.Rejected, 0, decidedBy, reason);
}
