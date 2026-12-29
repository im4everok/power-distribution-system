namespace Dispatch.IntegrationTests.Hosting;

/// <summary>One status change in a <see cref="DispatchAnswer"/>.</summary>
internal sealed record HistoryEntry(
    string? OldStatus, string NewStatus, DateTimeOffset ChangedAtUtc, string ChangedBy, string Reason);
