using Dispatch.Application.Abstractions;
using Dispatch.Domain.Dispatches;
using Microsoft.Extensions.Logging;

namespace Dispatch.Application.SendInstruction;

/// <summary>Saves an instruction just before it is sent, so that a company is never contacted without a record of it.</summary>
public sealed class RecordSentInstructionHandler(
    IDispatchStore store, TimeProvider clock, ILogger<RecordSentInstructionHandler> logger)
{
    /// <summary>Saves the instruction. It is safe to run twice: the second time changes nothing.</summary>
    public async Task Handle(InstructionToSend instruction, CancellationToken cancellationToken)
    {
        ReductionDispatch dispatch = await store.LoadForChange(instruction.EventId, cancellationToken);

        if (!dispatch.RecordSentInstruction(
            instruction.InstructionId, instruction.Company, instruction.AmountMw, clock.GetUtcNow()))
        {
            logger.LogInformation(
                "Instruction {InstructionId} for event {EventId} was already saved by an earlier run",
                instruction.InstructionId,
                instruction.EventId);
            return;
        }

        await store.SaveChanges(cancellationToken);
    }
}
