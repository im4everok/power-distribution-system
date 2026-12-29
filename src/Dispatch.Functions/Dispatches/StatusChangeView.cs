using Dispatch.Domain.Dispatches;

namespace Dispatch.Functions.Dispatches;

/// <summary>One entry in the history, as the caller sees it.</summary>
internal sealed record StatusChangeView(
    string? OldStatus, string NewStatus, DateTimeOffset ChangedAtUtc, string ChangedBy, string Reason)
{
    /// <summary>Converts one status change.</summary>
    public static StatusChangeView From<TStatus>(StatusChange<TStatus> change)
        where TStatus : struct, Enum =>
        new(change.OldStatus?.ToString(), change.NewStatus.ToString(), change.ChangedAtUtc, change.ChangedBy, change.Reason);
}
