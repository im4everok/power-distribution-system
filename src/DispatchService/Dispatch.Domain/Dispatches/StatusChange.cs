namespace Dispatch.Domain.Dispatches;

/// <summary>One entry in the history of a dispatch or an instruction. Entries are only added, never changed.</summary>
public sealed class StatusChange<TStatus>
    where TStatus : struct, Enum
{
    internal StatusChange(TStatus? oldStatus, TStatus newStatus, ChangeDetails details)
        : this(oldStatus, newStatus, details.ChangedAtUtc, details.ChangedBy, details.Reason)
    {
    }

    // Entity Framework uses this constructor, and matches the parameters to the properties by name.
    private StatusChange(
        TStatus? oldStatus, TStatus newStatus, DateTimeOffset changedAtUtc, string changedBy, string reason)
    {
        OldStatus = oldStatus;
        NewStatus = newStatus;
        ChangedAtUtc = changedAtUtc;
        ChangedBy = changedBy;
        Reason = reason;
    }

    /// <summary>The status before the change, or <see langword="null"/> for the first entry.</summary>
    public TStatus? OldStatus { get; }

    /// <summary>The status after the change.</summary>
    public TStatus NewStatus { get; }

    /// <summary>When the status changed.</summary>
    public DateTimeOffset ChangedAtUtc { get; }

    /// <summary>Who or what changed the status.</summary>
    public string ChangedBy { get; }

    /// <summary>Why the status changed.</summary>
    public string Reason { get; }
}
