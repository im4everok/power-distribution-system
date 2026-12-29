using Dispatch.Domain.Dispatches;

namespace Dispatch.Application.SendInstruction;

/// <summary>What came back for one instruction, on its way to the database.</summary>
public sealed record ReceivedAnswer(string EventId, Guid InstructionId, CompanyAnswer Answer);
