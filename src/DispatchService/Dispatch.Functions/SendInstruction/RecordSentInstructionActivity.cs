using Dispatch.Application.SendInstruction;
using Dispatch.Functions.Errors;
using Microsoft.Azure.Functions.Worker;

namespace Dispatch.Functions.SendInstruction;

/// <summary>The workflow's step that saves an instruction just before it is sent.</summary>
public sealed class RecordSentInstructionActivity(RecordSentInstructionHandler handler)
{
    /// <summary>Safe to run twice.</summary>
    [Function(nameof(RecordSentInstructionActivity))]
    public Task Run(
        [ActivityTrigger] InstructionToSend instruction, FunctionContext context, CancellationToken cancellationToken)
    {
        context.SetEventId(instruction.EventId);
        return handler.Handle(instruction, cancellationToken);
    }
}
