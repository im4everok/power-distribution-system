using System.Globalization;
using Dispatch.Domain.Dispatches;

namespace Dispatch.Functions.Companies;

/// <summary>What a company sends back. Nothing in it can be trusted before <see cref="ToAnswer"/> has checked it.</summary>
internal sealed record CompanyAnswerBody(Guid? InstructionId, string? Decision, decimal? AcceptedMw)
{
    private const int MaxAmountDecimals = 3;

    /// <summary>Converts the body to an answer. One that makes no sense becomes Unknown, with the reason.</summary>
    public CompanyAnswer ToAnswer(InstructionToSend instruction)
    {
        if (InstructionId != instruction.InstructionId)
        {
            return CompanyAnswer.Unknown("The answer is about another instruction");
        }

        // The company's own text isn't repeated in a reason: it could contain anything.
        return Decision switch
        {
            "Accepted" => CheckAcceptedAmount(instruction.AmountMw),
            "Rejected" when AcceptedMw is null or 0 => CompanyAnswer.Reject(),
            "Rejected" => CompanyAnswer.Unknown("The answer says Rejected, but also accepts an amount"),
            _ => CompanyAnswer.Unknown("The answer says neither Accepted nor Rejected"),
        };
    }

    private CompanyAnswer CheckAcceptedAmount(decimal askedMw)
    {
        if (AcceptedMw is not { } acceptedMw)
        {
            return CompanyAnswer.Unknown("The answer says Accepted, but not how much");
        }

        bool isPossible = acceptedMw > 0 && acceptedMw <= askedMw
            && decimal.Round(acceptedMw, MaxAmountDecimals) == acceptedMw;

        return isPossible
            ? CompanyAnswer.Accept(acceptedMw)
            : CompanyAnswer.Unknown(string.Create(
                CultureInfo.InvariantCulture, $"The answer accepts {acceptedMw} MW, but {askedMw:0.###} MW was asked"));
    }
}
