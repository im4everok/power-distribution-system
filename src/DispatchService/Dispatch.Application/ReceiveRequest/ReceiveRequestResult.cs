namespace Dispatch.Application.ReceiveRequest;

/// <summary>What became of a request. It is always one of the records inside.</summary>
public abstract record ReceiveRequestResult
{
    private ReceiveRequestResult()
    {
    }

    /// <summary>The workflow was started, and does the rest.</summary>
    public sealed record Received(string EventId) : ReceiveRequestResult;

    /// <summary>Something in the request is wrong. Nothing was started.</summary>
    public sealed record Invalid(IReadOnlyDictionary<string, string[]> Errors) : ReceiveRequestResult;

    /// <summary>The event ID was used before, so nothing changed.</summary>
    public sealed record AlreadyReceived(string EventId) : ReceiveRequestResult;
}
