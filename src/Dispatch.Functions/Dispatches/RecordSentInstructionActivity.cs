using Dispatch.Domain.Dispatches;
using Dispatch.Functions.Companies;
using Dispatch.Functions.Errors;
using Dispatch.Infrastructure.Database;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace Dispatch.Functions.Dispatches;

/// <summary>Saves an instruction just before it is sent, so that a company is never contacted without a record of it.</summary>
public sealed class RecordSentInstructionActivity(
    DispatchDbContext database, TimeProvider clock, ILogger<RecordSentInstructionActivity> logger)
{
    /// <summary>Saves the instruction. It is safe to run twice: the second time changes nothing.</summary>
    [Function(nameof(RecordSentInstructionActivity))]
    public async Task Run(
        [ActivityTrigger] InstructionToSend instruction, FunctionContext context, CancellationToken cancellationToken)
    {
        context.SetEventId(instruction.EventId);
        ReductionDispatch dispatch = await database.LoadForChange(instruction.EventId, cancellationToken);

        if (!dispatch.RecordSentInstruction(
            instruction.InstructionId, instruction.Company, instruction.AmountMw, clock.GetUtcNow()))
        {
            logger.LogInformation(
                "Instruction {InstructionId} for event {EventId} was already saved by an earlier run",
                instruction.InstructionId,
                instruction.EventId);
            return;
        }

        await database.SaveChangesAsync(cancellationToken);
    }
}
