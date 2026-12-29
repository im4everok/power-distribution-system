using System.Diagnostics;
using Dispatch.Api.Errors;
using Dispatch.Api.Http;
using Dispatch.Application.GetDispatch;

namespace Dispatch.Api.GetDispatch;

/// <summary>Lets the grid operator see what became of a request.</summary>
internal static class GetDispatchEndpoint
{
    extension(IEndpointRouteBuilder routes)
    {
        /// <summary>Adds the endpoint.</summary>
        public void MapGetDispatchEndpoint() => routes.MapGet("/api/dispatches/{eventId}", Get).WithName("GetDispatch");
    }

    /// <summary>Returns the address where the status of a request can be read.</summary>
    public static string GetUrl(string eventId) => $"/api/dispatches/{eventId}";

    /// <summary>Returns the dispatch with its history, or tells that it was received but isn't saved.</summary>
    private static async Task<IResult> Get(
        string eventId, HttpContext context, GetDispatchHandler handler, CancellationToken cancellationToken)
    {
        context.SetEventId(eventId);

        return await handler.Handle(eventId, cancellationToken) switch
        {
            GetDispatchResult.Found found => Results.Ok(DispatchView.From(found.Dispatch)),
            GetDispatchResult.NotSavedYet waiting => Results.Ok(UnsavedDispatchView.Received(waiting.EventId)),
            GetDispatchResult.NeverSaved lost => Results.Ok(UnsavedDispatchView.NotSaved(lost.EventId)),
            GetDispatchResult.NotFound => Problems.RequestNotFound(),
            _ => throw new UnreachableException(),
        };
    }
}
