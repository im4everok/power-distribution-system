using System.Globalization;

namespace Dispatch.Domain.Dispatches;

/// <summary>What came back after sending an instruction. A refusal and a missing answer are normal results, not errors.</summary>
/// <param name="Status">What the answer means for the instruction.</param>
/// <param name="ConfirmedMw">How much the company agreed to reduce. Zero unless it accepted.</param>
/// <param name="Reason">The explanation for the history.</param>
public sealed record CompanyAnswer(InstructionStatus Status, decimal ConfirmedMw, string Reason)
{
    /// <summary>The company agreed to reduce this much.</summary>
    public static CompanyAnswer Accept(decimal amountMw) => new(
        InstructionStatus.Accepted, amountMw, string.Create(CultureInfo.InvariantCulture, $"Accepted {amountMw:0.###} MW"));

    /// <summary>The company refused.</summary>
    public static CompanyAnswer Reject() => new(InstructionStatus.Rejected, 0, "The company refused");

    /// <summary>There was no answer, or none that can be used.</summary>
    public static CompanyAnswer Unknown(string reason) => new(InstructionStatus.Unknown, 0, reason);
}
