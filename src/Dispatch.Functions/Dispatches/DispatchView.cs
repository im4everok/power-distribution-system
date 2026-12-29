using Dispatch.Domain.Dispatches;

namespace Dispatch.Functions.Dispatches;

/// <summary>A saved dispatch, as the caller sees it.</summary>
internal sealed record DispatchView(
    string EventId,
    string Status,
    decimal AmountMw,
    decimal ConfirmedMw,
    DateTimeOffset StartTimeUtc,
    DateTimeOffset EndTimeUtc,
    IReadOnlyList<InstructionView> Instructions,
    IReadOnlyList<StatusChangeView> History)
{
    /// <summary>Converts a dispatch and its history.</summary>
    public static DispatchView From(ReductionDispatch dispatch) => new(
        dispatch.EventId,
        dispatch.Status.ToString(),
        dispatch.AmountMw,
        dispatch.ConfirmedMw,
        dispatch.StartTimeUtc,
        dispatch.EndTimeUtc,
        dispatch.Instructions.Select(InstructionView.From).ToList(),
        dispatch.History.Select(StatusChangeView.From).ToList());
}
