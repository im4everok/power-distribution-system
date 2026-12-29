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

    /// <summary>Whether the company gave its final answer.</summary>
    public bool IsSettled => Status is InstructionStatus.Accepted or InstructionStatus.Rejected;

    internal bool HasAnswer(CompanyAnswer answer) => Status == answer.Status && ConfirmedMw == answer.ConfirmedMw;

    internal void RecordAnswer(CompanyAnswer answer, DateTimeOffset answeredAtUtc)
    {
        if (IsSettled || answer.Status == InstructionStatus.Sent)
        {
            throw new InvalidOperationException($"Instruction {InstructionId} can't go from {Status} to {answer.Status}.");
        }

        string changedBy = answer.Status == InstructionStatus.Unknown ? ReductionDispatch.ChangedBySystem : Company;
        history.Add(new StatusChange<InstructionStatus>(
            Status, answer.Status, new ChangeDetails(answeredAtUtc, changedBy, answer.Reason)));
        Status = answer.Status;
        ConfirmedMw = answer.ConfirmedMw;
    }
}
