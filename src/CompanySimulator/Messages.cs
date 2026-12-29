namespace CompanySimulator;

/// <summary>The request to use less power for some time.</summary>
internal sealed record Instruction(
    Guid InstructionId, decimal AmountMw, DateTimeOffset StartTimeUtc, DateTimeOffset EndTimeUtc);

/// <summary>What the company says it will do.</summary>
internal sealed record Answer(Guid InstructionId, string Decision, decimal AcceptedMw);

/// <summary>What the company received, repeats included, and how much it really reduced.</summary>
internal sealed record Report(IReadOnlyList<Instruction> Received, decimal ReducedMw);
