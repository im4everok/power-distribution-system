using Dispatch.Application.Abstractions;
using Dispatch.Domain.Dispatches;
using Microsoft.Extensions.Logging;

namespace Dispatch.Application.SendInstruction;

/// <summary>Sends one instruction to one company.</summary>
public sealed class SendInstructionHandler(ICompanyClient company, ILogger<SendInstructionHandler> logger)
{
    /// <summary>
    /// Returns what came back. When it runs twice, the company recognises the instruction by its ID and acts only once.
    /// </summary>
    public async Task<CompanyAnswer> Handle(InstructionToSend instruction, CancellationToken cancellationToken)
    {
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
