using Dispatch.Domain.Dispatches;

namespace Dispatch.Functions.Dispatches;

/// <summary>One instruction to a company, as the caller sees it.</summary>
internal sealed record InstructionView(
    Guid InstructionId,
    string Company,
    string Status,
    decimal AmountMw,
    decimal ConfirmedMw,
    IReadOnlyList<StatusChangeView> History)
{
    /// <summary>Converts an instruction and its history.</summary>
    public static InstructionView From(CompanyInstruction instruction) => new(
        instruction.InstructionId,
        instruction.Company,
        instruction.Status.ToString(),
        instruction.AmountMw,
        instruction.ConfirmedMw,
        instruction.History.Select(StatusChangeView.From).ToList());
}
