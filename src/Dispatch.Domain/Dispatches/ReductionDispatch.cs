using System.Globalization;

namespace Dispatch.Domain.Dispatches;

/// <summary>What was done with one <see cref="ReductionRequest"/>. Every status change is kept in the history.</summary>
public sealed class ReductionDispatch
{
    internal const string ChangedBySystem = "System";

    private readonly List<StatusChange<DispatchStatus>> history = [];
    private readonly List<CompanyInstruction> instructions = [];

    /// <summary>Creates the dispatch for a new request.</summary>
    public static ReductionDispatch Create(ReductionRequest request)
    {
        var dispatch = new ReductionDispatch(request.EventId, request.AmountMw, request.StartTimeUtc, request.EndTimeUtc);
        dispatch.history.Add(new StatusChange<DispatchStatus>(
            null, DispatchStatus.Requested, new ChangeDetails(request.ReceivedAtUtc, "Grid operator", "Request received")));
        return dispatch;
    }

    // Entity Framework uses this constructor too, and matches the parameters to the properties by name.
    private ReductionDispatch(string eventId, decimal amountMw, DateTimeOffset startTimeUtc, DateTimeOffset endTimeUtc)
    {
        EventId = eventId;
        AmountMw = amountMw;
        StartTimeUtc = startTimeUtc;
        EndTimeUtc = endTimeUtc;
    }

    /// <summary>The ID that the grid operator gave the request.</summary>
    public string EventId { get; }

    /// <summary>How much less power to use, in megawatts.</summary>
    public decimal AmountMw { get; }

    /// <summary>When the reduction starts.</summary>
    public DateTimeOffset StartTimeUtc { get; }

    /// <summary>When the reduction ends.</summary>
    public DateTimeOffset EndTimeUtc { get; }

    /// <summary>How far the dispatch is now.</summary>
    public DispatchStatus Status { get; private set; } = DispatchStatus.Requested;

    /// <summary>How much the companies agreed to reduce together, in megawatts.</summary>
    public decimal ConfirmedMw => instructions.Sum(instruction => instruction.ConfirmedMw);

    /// <summary>What the companies were asked to do.</summary>
    public IReadOnlyList<CompanyInstruction> Instructions => instructions;

    /// <summary>Every status change, oldest first.</summary>
    public IReadOnlyList<StatusChange<DispatchStatus>> History => history;

    /// <summary>Changes the status, and adds the change to the history.</summary>
    /// <exception cref="InvalidOperationException">A dispatch can't go from its current status to the new one.</exception>
    public void ChangeStatus(DispatchStatus newStatus, ChangeDetails details)
    {
        if (!FindAllowedChanges(Status).Contains(newStatus))
        {
            throw new InvalidOperationException($"Dispatch {EventId} can't go from {Status} to {newStatus}.");
        }

        history.Add(new StatusChange<DispatchStatus>(Status, newStatus, details));
        Status = newStatus;
    }

    /// <summary>
    /// Records that the instruction is about to be sent. Returns <see langword="false"/> when that was already recorded.
    /// </summary>
    /// <exception cref="InvalidOperationException">The dispatch already has another instruction, or has ended.</exception>
    public bool RecordSentInstruction(Guid instructionId, string company, decimal amountMw, DateTimeOffset sentAtUtc)
    {
        if (instructions.Exists(instruction => instruction.InstructionId == instructionId))
        {
            return false;
        }

        ChangeStatus(DispatchStatus.InProgress, new ChangeDetails(sentAtUtc, ChangedBySystem, "Started contacting companies"));
        instructions.Add(new CompanyInstruction(
            instructionId, company, amountMw, new ChangeDetails(sentAtUtc, ChangedBySystem, "Instruction sent")));
        return true;
    }

    /// <summary>
    /// Records what came back from the company, and ends the dispatch when nothing is open any more. Returns
    /// <see langword="false"/> when this answer was already recorded.
    /// </summary>
    /// <exception cref="InvalidOperationException">The instruction already has another, final answer.</exception>
    public bool RecordAnswer(Guid instructionId, CompanyAnswer answer, DateTimeOffset answeredAtUtc)
    {
        CompanyInstruction instruction = FindInstruction(instructionId);
        if (instruction.HasAnswer(answer))
        {
            return false;
        }

        instruction.RecordAnswer(answer, answeredAtUtc);
        EndWhenSettled(answeredAtUtc);
        return true;
    }

    /// <summary>
    /// Records what the operator decided about an Unknown instruction, and ends the dispatch when nothing is open any more.
    /// Returns <see langword="false"/> when this decision was already recorded.
    /// </summary>
    /// <exception cref="InvalidOperationException">The instruction isn't Unknown.</exception>
    public bool RecordDecision(Guid instructionId, OperatorDecision decision, DateTimeOffset decidedAtUtc)
    {
        CompanyInstruction instruction = FindInstruction(instructionId);
        if (instruction.HasDecision(decision))
        {
            return false;
        }

        instruction.RecordDecision(decision, decidedAtUtc);
        EndWhenSettled(decidedAtUtc);
        return true;
    }

    private CompanyInstruction FindInstruction(Guid instructionId) =>
        instructions.Single(candidate => candidate.InstructionId == instructionId);

    private void EndWhenSettled(DateTimeOffset settledAtUtc)
    {
        if (instructions.TrueForAll(candidate => candidate.IsSettled))
        {
            End(settledAtUtc);
        }
    }

    private void End(DateTimeOffset endedAtUtc)
    {
        DispatchStatus endStatus = ConfirmedMw switch
        {
            0 => DispatchStatus.Failed,
            _ when ConfirmedMw < AmountMw => DispatchStatus.PartiallyCompleted,
            _ => DispatchStatus.Completed,
        };

        string reason = string.Create(CultureInfo.InvariantCulture, $"Confirmed {ConfirmedMw:0.###} of {AmountMw:0.###} MW");
        ChangeStatus(endStatus, new ChangeDetails(endedAtUtc, ChangedBySystem, reason));
    }

    private static DispatchStatus[] FindAllowedChanges(DispatchStatus status) => status switch
    {
        DispatchStatus.Requested => [DispatchStatus.InProgress, DispatchStatus.Failed, DispatchStatus.Cancelled],
        DispatchStatus.InProgress =>
        [
            DispatchStatus.Completed,
            DispatchStatus.PartiallyCompleted,
            DispatchStatus.Failed,
            DispatchStatus.Cancelled,
        ],
        _ => [], // The other statuses are final.
    };
}
