using Dispatch.Domain.Dispatches;

namespace Dispatch.Application.SettleInstruction;

/// <summary>What the operator decided about one instruction, on its way to the database.</summary>
public sealed record ReceivedDecision(string EventId, Guid InstructionId, OperatorDecision Decision);
