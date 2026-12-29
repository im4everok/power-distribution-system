using Dispatch.Application.SendInstruction;
using Dispatch.Domain.Dispatches;
using Dispatch.Functions.Errors;
using Microsoft.Azure.Functions.Worker;

namespace Dispatch.Functions.SendInstruction;

/// <summary>The workflow's step that sends an instruction to a company.</summary>
public sealed class SendInstructionActivity(SendInstructionHandler handler)
{
    /// <summary>Returns what came back. Safe to run twice, because the company recognises the instruction.</summary>
    [Function(nameof(SendInstructionActivity))]
    public Task<CompanyAnswer> Run(
        [ActivityTrigger] InstructionToSend instruction, FunctionContext context, CancellationToken cancellationToken)
    {
        context.SetEventId(instruction.EventId);
        return handler.Handle(instruction, cancellationToken);
    }
}
