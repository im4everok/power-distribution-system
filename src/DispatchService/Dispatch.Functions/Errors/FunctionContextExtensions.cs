using Dispatch.Domain.Dispatches;
using Microsoft.Azure.Functions.Worker;

namespace Dispatch.Functions.Errors;

/// <summary>Remembers which request a function works on, so that an error can be logged with its event ID.</summary>
internal static class FunctionContextExtensions
{
    private const string EventIdKey = "EventId";

    extension(FunctionContext context)
    {
        /// <summary>Stores the event ID. Other text is ignored: it comes from outside, and would end up in the log.</summary>
        public void SetEventId(string? eventId)
        {
            if (ReductionRequest.IsValidEventId(eventId))
            {
                context.Items[EventIdKey] = eventId!;
            }
        }

        /// <summary>Returns the event ID, or "(unknown)" when the function didn't get that far.</summary>
        public string GetEventId() => context.Items.TryGetValue(EventIdKey, out object? value) ? (string)value : "(unknown)";
    }
}
