using Dispatch.Domain.Dispatches;

namespace Dispatch.Functions.Dispatches;

/// <summary>A saved dispatch, as the caller sees it.</summary>
internal sealed record DispatchView(
    string EventId,
    string Status,
    decimal AmountMw,
    DateTimeOffset StartTimeUtc,
    DateTimeOffset EndTimeUtc,
    IReadOnlyList<StatusChangeView> History)
{
    /// <summary>Converts a dispatch and its history.</summary>
    public static DispatchView From(ReductionDispatch dispatch) => new(
        dispatch.EventId,
        dispatch.Status.ToString(),
        dispatch.AmountMw,
        dispatch.StartTimeUtc,
        dispatch.EndTimeUtc,
        dispatch.History.Select(StatusChangeView.From).ToList());
}
