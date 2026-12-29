namespace Dispatch.Domain.Dispatches;

/// <summary>What was done with one <see cref="ReductionRequest"/>. Every status change is kept in the history.</summary>
public sealed class ReductionDispatch
{
    private readonly List<StatusChange> history = [];

    /// <summary>Creates the dispatch for a new request.</summary>
    public static ReductionDispatch Create(ReductionRequest request)
    {
        var dispatch = new ReductionDispatch(request.EventId, request.AmountMw, request.StartTimeUtc, request.EndTimeUtc);
        dispatch.history.Add(new StatusChange(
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

    /// <summary>Every status change, oldest first.</summary>
    public IReadOnlyList<StatusChange> History => history;

    /// <summary>Changes the status, and adds the change to the history.</summary>
    /// <exception cref="InvalidOperationException">A dispatch can't go from its current status to the new one.</exception>
    public void ChangeStatus(DispatchStatus newStatus, ChangeDetails details)
    {
        if (!FindAllowedChanges(Status).Contains(newStatus))
        {
            throw new InvalidOperationException($"Dispatch {EventId} can't go from {Status} to {newStatus}.");
        }

        history.Add(new StatusChange(Status, newStatus, details));
        Status = newStatus;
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
