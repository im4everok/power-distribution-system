namespace Dispatch.IntegrationTests.Hosting;

/// <summary>One instruction in a <see cref="DispatchAnswer"/>.</summary>
internal sealed record InstructionAnswer(
    Guid InstructionId,
    string Company,
    string Status,
    decimal AmountMw,
    decimal ConfirmedMw,
    IReadOnlyList<HistoryEntry> History);
