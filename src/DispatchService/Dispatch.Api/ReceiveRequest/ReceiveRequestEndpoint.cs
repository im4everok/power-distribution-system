using System.Diagnostics;
using Dispatch.Api.Errors;
using Dispatch.Api.GetDispatch;
using Dispatch.Api.Http;
using Dispatch.Application.ReceiveRequest;

namespace Dispatch.Api.ReceiveRequest;

/// <summary>Lets the grid operator send a request.</summary>
internal static class ReceiveRequestEndpoint
{
    extension(IEndpointRouteBuilder routes)
    {
        /// <summary>Adds the endpoint.</summary>
        public void MapReceiveRequestEndpoint() =>
            routes.MapPost("/api/dispatches", Receive).WithName("ReceiveDispatchRequest");
    }

    /// <summary>Answers 202 for a new request, 400 for an invalid one, and 409 when the event ID was used before.</summary>
    private static async Task<IResult> Receive(
        HttpRequest httpRequest, ReceiveRequestHandler handler, CancellationToken cancellationToken)
    {
        (RequestInput? input, IResult? problem) = await httpRequest.ReadJson<RequestInput>(cancellationToken);
        if (problem is not null)
        {
            return problem;
        }

        httpRequest.HttpContext.SetEventId(input?.EventId);

        return await handler.Handle(input ?? RequestInput.Empty, cancellationToken) switch
        {
            ReceiveRequestResult.Received received =>
                Results.Accepted(GetDispatchEndpoint.GetUrl(received.EventId), UnsavedDispatchView.Received(received.EventId)),
            ReceiveRequestResult.Invalid invalid => Results.ValidationProblem(invalid.Errors),
            ReceiveRequestResult.AlreadyReceived repeated => Problems.Conflict(
                $"A request with eventId {repeated.EventId} was already received, so this one changed nothing. " +
                $"See {GetDispatchEndpoint.GetUrl(repeated.EventId)}."),
            _ => throw new UnreachableException(),
        };
    }
}
