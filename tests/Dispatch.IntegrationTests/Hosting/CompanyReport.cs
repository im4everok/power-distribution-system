namespace Dispatch.IntegrationTests.Hosting;

/// <summary>What the simulated company received, repeats included, and how much it really reduced.</summary>
internal sealed record CompanyReport(IReadOnlyList<ReceivedInstruction> Received, decimal ReducedMw);

/// <summary>One instruction as the simulated company received it.</summary>
internal sealed record ReceivedInstruction(
    Guid InstructionId, decimal AmountMw, DateTimeOffset StartTimeUtc, DateTimeOffset EndTimeUtc);
