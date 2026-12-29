namespace Dispatch.Functions.Dispatches;

/// <summary>What the caller sees of a request that was received, but has no saved dispatch.</summary>
internal sealed record UnsavedDispatchView(string EventId, string Status, string Message)
{
    /// <summary>The workflow is still going to save the dispatch.</summary>
    public static UnsavedDispatchView Received(string eventId) =>
        new(eventId, "Received", "The request was received, but its dispatch hasn't started yet.");

    /// <summary>The workflow gave up.</summary>
    public static UnsavedDispatchView NotSaved(string eventId) =>
        new(
            eventId,
            "NotSaved",
            "The dispatch could not be saved, and no company was contacted. Send it again with a new eventId.");
}
