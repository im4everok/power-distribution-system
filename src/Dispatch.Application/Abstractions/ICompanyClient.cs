using Dispatch.Application.SendInstruction;
using Dispatch.Domain.Dispatches;

namespace Dispatch.Application.Abstractions;

/// <summary>Reaches the companies.</summary>
public interface ICompanyClient
{
    /// <summary>
    /// Sends the instruction once and waits for the answer. When there is no usable answer, the result is Unknown: the company
    /// may have acted all the same. The result also says whether it can help to send the instruction again.
    /// </summary>
    Task<CompanyAnswer> Send(InstructionToSend instruction, CancellationToken cancellationToken);
}
