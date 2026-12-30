using System.Diagnostics;
using Dispatch.Api.Errors;
using Dispatch.Api.GetDispatch;
using Dispatch.Api.Http;
using Dispatch.Application.ReceiveOperatorDecision;

namespace Dispatch.Api.ReceiveOperatorDecision;

/// <summary>Lets the operator settle an instruction that the company gave no usable answer to.</summary>
internal static class ReceiveOperatorDecisionEndpoint
{
    extension(IEndpointRouteBuilder routes)
    {
        /// <summary>Adds the endpoint.</summary>
        public void MapReceiveOperatorDecisionEndpoint() =>
            routes.MapPost("/api/dispatches/{eventId}/instructions/{instructionId:guid}/decision", Receive)
                .WithName("ReceiveOperatorDecision");
    }

    /// <summary>
    /// Answers 202 when the workflow has the decision, 400 for an invalid one, 404 when there is no such instruction, and 409
    /// when it can't be settled any more.
    /// </summary>
    private static async Task<IResult> Receive(
        string eventId,
        Guid instructionId,
        HttpRequest httpRequest,
        ReceiveOperatorDecisionHandler handler,
        CancellationToken cancellationToken)
    {
        (OperatorDecisionInput? input, IResult? problem) = await httpRequest.ReadJson<OperatorDecisionInput>(cancellationToken);
        if (problem is not null)
        {
            return problem;
        }

        httpRequest.HttpContext.SetEventId(eventId);

        return await handler.Handle(eventId, instructionId, input ?? OperatorDecisionInput.Empty, cancellationToken) switch
        {
            ReceiveOperatorDecisionResult.Received received => Results.Accepted(
                GetDispatchEndpoint.GetUrl(received.EventId),
                ReceivedOperatorDecisionView.For(received.EventId, received.InstructionId)),
            ReceiveOperatorDecisionResult.Invalid invalid => Results.ValidationProblem(invalid.Errors),
            ReceiveOperatorDecisionResult.RequestNotFound => Problems.RequestNotFound(),
            ReceiveOperatorDecisionResult.InstructionNotFound =>
                Problems.NotFound("No dispatch with this eventId has this instruction."),
            ReceiveOperatorDecisionResult.NotUnknown settled => Problems.Conflict(
                $"The instruction is {settled.Status}. Only an Unknown one can be settled, so this changed nothing."),
            ReceiveOperatorDecisionResult.WorkflowStopped => Problems.Conflict(
                "The workflow of this dispatch has stopped, so nothing can save a decision. This changed nothing."),
            _ => throw new UnreachableException(),
        };
    }
}
