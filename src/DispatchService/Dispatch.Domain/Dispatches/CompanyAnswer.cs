using System.Globalization;

namespace Dispatch.Domain.Dispatches;

/// <summary>What came back after sending an instruction. A refusal and a missing answer are normal results, not errors.</summary>
/// <param name="Status">What the answer means for the instruction.</param>
/// <param name="ConfirmedMw">How much the company agreed to reduce. Zero unless it accepted.</param>
/// <param name="Reason">The explanation for the history.</param>
public sealed record CompanyAnswer(InstructionStatus Status, decimal ConfirmedMw, string Reason)
{
    /// <summary>Whether sending the same instruction again can still bring a usable answer.</summary>
    public bool MayStillAnswer { get; init; }

    /// <summary>The company agreed to reduce this much.</summary>
    public static CompanyAnswer Accept(decimal amountMw) => new(
        InstructionStatus.Accepted, amountMw, string.Create(CultureInfo.InvariantCulture, $"Accepted {amountMw:0.###} MW"));

    /// <summary>The company refused.</summary>
    public static CompanyAnswer Reject() => new(InstructionStatus.Rejected, 0, "The company refused");

    /// <summary>There is no usable answer, and sending the instruction again won't bring one.</summary>
    public static CompanyAnswer Unknown(string reason) => new(InstructionStatus.Unknown, 0, reason);

    /// <summary>There is no answer yet, for a reason that may be temporary.</summary>
    public static CompanyAnswer UnknownForNow(string reason) => Unknown(reason) with { MayStillAnswer = true };
}
