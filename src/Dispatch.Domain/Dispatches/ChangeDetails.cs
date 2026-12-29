namespace Dispatch.Domain.Dispatches;

/// <summary>When a status changed, who or what changed it, and why.</summary>
public sealed record ChangeDetails(DateTimeOffset ChangedAtUtc, string ChangedBy, string Reason);
