using Dispatch.Domain.Dispatches;
using Dispatch.Functions.Errors;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace Dispatch.Functions.Companies;

/// <summary>Sends one instruction to one company.</summary>
public sealed class SendInstructionActivity(CompanyClient company, ILogger<SendInstructionActivity> logger)
{
    /// <summary>
    /// Returns what came back. When it runs twice, the company recognises the instruction by its ID and acts only once.
    /// </summary>
    [Function(nameof(SendInstructionActivity))]
    public async Task<CompanyAnswer> Run(
        [ActivityTrigger] InstructionToSend instruction, FunctionContext context, CancellationToken cancellationToken)
    {
        context.SetEventId(instruction.EventId);
        CompanyAnswer answer = await company.Send(instruction, cancellationToken);

        if (answer.Status == InstructionStatus.Unknown)
        {
            logger.LogWarning(
                "No usable answer from {Company} to instruction {InstructionId} for event {EventId}: {Reason}",
                instruction.Company,
                instruction.InstructionId,
                instruction.EventId,
                answer.Reason);
        }
        else
        {
            logger.LogInformation(
                "{Company} answered instruction {InstructionId} for event {EventId}: {Status}, {ConfirmedMw} MW",
                instruction.Company,
                instruction.InstructionId,
                instruction.EventId,
                answer.Status,
                answer.ConfirmedMw);
        }

        return answer;
    }
}
