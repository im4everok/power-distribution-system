using System.Diagnostics;
using Dispatch.Api.Errors;
using Dispatch.Api.GetDispatch;
using Dispatch.Api.Http;
using Dispatch.Application.SettleInstruction;

namespace Dispatch.Api.SettleInstruction;

/// <summary>Lets the operator settle an instruction that the company gave no usable answer to.</summary>
internal static class SettleInstructionEndpoint
{
    extension(IEndpointRouteBuilder routes)
    {
        /// <summary>Adds the endpoint.</summary>
        public void MapSettleInstructionEndpoint() =>
            routes.MapPost("/api/dispatches/{eventId}/instructions/{instructionId:guid}/decision", Settle)
                .WithName("SettleInstruction");
    }

    /// <summary>
    /// Answers 202 when the workflow has the decision, 400 for an invalid one, 404 when there is no such instruction, and 409
    /// when it can't be settled any more.
    /// </summary>
    private static async Task<IResult> Settle(
        string eventId,
        Guid instructionId,
        HttpRequest httpRequest,
        SettleInstructionHandler handler,
        CancellationToken cancellationToken)
    {
        (DecisionInput? input, IResult? problem) = await httpRequest.ReadJson<DecisionInput>(cancellationToken);
        if (problem is not null)
        {
            return problem;
        }

        httpRequest.HttpContext.SetEventId(eventId);

        return await handler.Handle(eventId, instructionId, input ?? DecisionInput.Empty, cancellationToken) switch
        {
            SettleInstructionResult.Received received => Results.Accepted(
                GetDispatchEndpoint.GetUrl(received.EventId),
                ReceivedDecisionView.For(received.EventId, received.InstructionId)),
            SettleInstructionResult.Invalid invalid => Results.ValidationProblem(invalid.Errors),
            SettleInstructionResult.RequestNotFound => Problems.RequestNotFound(),
            SettleInstructionResult.InstructionNotFound =>
                Problems.NotFound("No dispatch with this eventId has this instruction."),
            SettleInstructionResult.NotUnknown settled => Problems.Conflict(
                $"The instruction is {settled.Status}. Only an Unknown one can be settled, so this changed nothing."),
            SettleInstructionResult.WorkflowStopped => Problems.Conflict(
                "The workflow of this dispatch has stopped, so nothing can save a decision. This changed nothing."),
            _ => throw new UnreachableException(),
        };
    }
}
