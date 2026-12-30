using System.Globalization;

namespace Dispatch.Domain.Dispatches;

/// <summary>What one company was asked to do for a dispatch, and what it answered.</summary>
public sealed class CompanyInstruction
{
    private readonly List<StatusChange<InstructionStatus>> history = [];

    internal CompanyInstruction(Guid instructionId, string company, decimal amountMw, ChangeDetails details)
        : this(instructionId, company, amountMw)
    {
        history.Add(new StatusChange<InstructionStatus>(null, InstructionStatus.Sent, details));
    }

    // Entity Framework uses this constructor, and matches the parameters to the properties by name.
    private CompanyInstruction(Guid instructionId, string company, decimal amountMw)
    {
        InstructionId = instructionId;
        Company = company;
        AmountMw = amountMw;
    }

    /// <summary>Stays the same when the instruction is sent again, so that the company can recognise it.</summary>
    public Guid InstructionId { get; }

    /// <summary>The company that was asked.</summary>
    public string Company { get; }

    /// <summary>How much less power the company was asked to use, in megawatts.</summary>
    public decimal AmountMw { get; }

    /// <summary>How much the company agreed to, in megawatts.</summary>
    public decimal ConfirmedMw { get; private set; }

    /// <summary>What is known about the instruction now.</summary>
    public InstructionStatus Status { get; private set; } = InstructionStatus.Sent;

    /// <summary>Every status change, oldest first.</summary>
    public IReadOnlyList<StatusChange<InstructionStatus>> History => history;

    /// <summary>Whether the outcome is final: the company answered, or the operator decided.</summary>
    public bool IsSettled => Status is InstructionStatus.Accepted or InstructionStatus.Rejected;

    /// <summary>
    /// Whether a company can agree to this amount: more than nothing, at most what it was asked, and no more precise than the
    /// database can keep.
    /// </summary>
    public static bool CanConfirm(decimal confirmedMw, decimal askedMw) =>
        confirmedMw > 0
        && confirmedMw <= askedMw
        && decimal.Round(confirmedMw, ReductionRequest.MaxAmountDecimals) == confirmedMw;

    internal bool HasAnswer(CompanyAnswer answer) => Status == answer.Status && ConfirmedMw == answer.ConfirmedMw;

    internal void RecordAnswer(CompanyAnswer answer, DateTimeOffset answeredAtUtc)
    {
        if (IsSettled || answer.Status == InstructionStatus.Sent)
        {
            throw new InvalidOperationException($"Instruction {InstructionId} can't go from {Status} to {answer.Status}.");
        }

        string changedBy = answer.Status == InstructionStatus.Unknown ? ReductionDispatch.ChangedBySystem : Company;
        Change(answer.Status, answer.ConfirmedMw, new ChangeDetails(answeredAtUtc, changedBy, answer.Reason));
    }

    internal bool HasDecision(OperatorDecision decision) =>
        Status == decision.Outcome && ConfirmedMw == decision.ConfirmedMw;

    internal void RecordOperatorDecision(OperatorDecision decision, DateTimeOffset decidedAtUtc)
    {
        if (Status != InstructionStatus.Unknown)
        {
            throw new InvalidOperationException(
                $"An operator can't settle instruction {InstructionId}, because it is {Status} and not Unknown.");
        }

        // The word before the name keeps an operator from looking like a company or the system in the history.
        var details = new ChangeDetails(decidedAtUtc, $"Operator {decision.DecidedBy}", decision.Reason);
        Change(decision.Outcome, decision.ConfirmedMw, details);
    }

    private void Change(InstructionStatus newStatus, decimal confirmedMw, ChangeDetails details)
    {
        bool isPossible = newStatus == InstructionStatus.Accepted ? CanConfirm(confirmedMw, AmountMw) : confirmedMw == 0;
        if (!isPossible)
        {
            throw new InvalidOperationException(string.Create(
                CultureInfo.InvariantCulture,
                $"Instruction {InstructionId} asked for {AmountMw} MW, so it can't be {newStatus} with {confirmedMw} MW."));
        }

        history.Add(new StatusChange<InstructionStatus>(Status, newStatus, details));
        Status = newStatus;
        ConfirmedMw = confirmedMw;
    }
}
