namespace Dispatch.IntegrationTests.Hosting;

/// <summary>The answer to reading a dispatch, declared here so that a change in the app's answer is noticed.</summary>
internal sealed record DispatchAnswer(
    string EventId,
    string Status,
    string? Message,
    decimal? AmountMw,
    decimal? ConfirmedMw,
    DateTimeOffset? StartTimeUtc,
    DateTimeOffset? EndTimeUtc,
    IReadOnlyList<InstructionAnswer>? Instructions,
    IReadOnlyList<HistoryEntry>? History);
