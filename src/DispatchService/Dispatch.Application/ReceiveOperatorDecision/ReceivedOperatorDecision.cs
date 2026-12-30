using Dispatch.Domain.Dispatches;

namespace Dispatch.Application.ReceiveOperatorDecision;

/// <summary>What the operator decided about one instruction, on its way to the database.</summary>
public sealed record ReceivedOperatorDecision(string EventId, Guid InstructionId, OperatorDecision Decision);
