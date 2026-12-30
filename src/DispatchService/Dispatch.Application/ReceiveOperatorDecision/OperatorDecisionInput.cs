using Dispatch.Domain.Dispatches;

namespace Dispatch.Application.ReceiveOperatorDecision;

/// <summary>
/// What the operator sends to settle an instruction. Nothing in it can be trusted before <see cref="Validate"/> finds no errors.
/// </summary>
public sealed record OperatorDecisionInput(string? Outcome, decimal? ConfirmedMw, string? DecidedBy, string? Reason)
{
    // Both have to fit in the history, the name together with the word before it.
    private const int MaxNameLength = 80;
    private const int MaxReasonLength = 500;

    /// <summary>A decision without any field.</summary>
    public static OperatorDecisionInput Empty { get; } = new(null, null, null, null);

    private bool IsAccepted => nameof(InstructionStatus.Accepted).Equals(Outcome, StringComparison.OrdinalIgnoreCase);

    private bool IsRejected => nameof(InstructionStatus.Rejected).Equals(Outcome, StringComparison.OrdinalIgnoreCase);

    /// <summary>Returns what is wrong, by field name. Empty when the decision is valid.</summary>
    /// <param name="askedMw">How much the company was asked to reduce.</param>
    public Dictionary<string, string[]> Validate(decimal askedMw)
    {
        var errors = new Dictionary<string, string[]>();

        if (!IsAccepted && !IsRejected)
        {
            errors["outcome"] = ["Required: Accepted or Rejected."];
        }

        if (IsAccepted && !(ConfirmedMw is { } confirmedMw && CompanyInstruction.CanConfirm(confirmedMw, askedMw)))
        {
            errors["confirmedMw"] =
            [
                FormattableString.Invariant($"Required: above 0, at most the {askedMw:0.###} MW that was asked, ") +
                $"with at most {ReductionRequest.MaxAmountDecimals} decimals.",
            ];
        }

        if (IsRejected && ConfirmedMw is not null)
        {
            errors["confirmedMw"] = ["Leave this out: a company that refused confirmed nothing."];
        }

        if (string.IsNullOrWhiteSpace(DecidedBy) || DecidedBy.Length > MaxNameLength)
        {
            errors["decidedBy"] = [$"Required: your name, at most {MaxNameLength} characters."];
        }

        if (string.IsNullOrWhiteSpace(Reason) || Reason.Length > MaxReasonLength)
        {
            errors["reason"] = [$"Required: how you know, at most {MaxReasonLength} characters."];
        }

        return errors;
    }

    /// <summary>Converts valid input to the decision that the rest of the app works with.</summary>
    public OperatorDecision ToDecision() => IsAccepted
        ? OperatorDecision.Accept(ConfirmedMw!.Value, DecidedBy!, Reason!)
        : OperatorDecision.Reject(DecidedBy!, Reason!);
}
