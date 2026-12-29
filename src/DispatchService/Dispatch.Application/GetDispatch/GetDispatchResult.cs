using Dispatch.Domain.Dispatches;

namespace Dispatch.Application.GetDispatch;

/// <summary>What is known about a request. It is always one of the records inside.</summary>
public abstract record GetDispatchResult
{
    private GetDispatchResult()
    {
    }

    /// <summary>The dispatch was saved.</summary>
    public sealed record Found(ReductionDispatch Dispatch) : GetDispatchResult;

    /// <summary>The request was received, and its workflow is still going to save the dispatch.</summary>
    public sealed record NotSavedYet(string EventId) : GetDispatchResult;

    /// <summary>The request was received, but its workflow gave up before the dispatch was saved.</summary>
    public sealed record NeverSaved(string EventId) : GetDispatchResult;

    /// <summary>No request with this event ID was received.</summary>
    public sealed record NotFound : GetDispatchResult;
}
