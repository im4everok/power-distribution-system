using Dispatch.Domain.Dispatches;

namespace Dispatch.Api.Errors;

/// <summary>Remembers which dispatch a call is about, so that an error can be logged with its event ID.</summary>
internal static class HttpContextExtensions
{
    private const string EventIdKey = "EventId";

    extension(HttpContext context)
    {
        /// <summary>Stores the event ID. Other text is ignored: it comes from outside, and would end up in the log.</summary>
        public void SetEventId(string? eventId)
        {
            if (ReductionRequest.IsValidEventId(eventId))
            {
                context.Items[EventIdKey] = eventId;
            }
        }

        /// <summary>Returns the event ID, or "(unknown)" when the call didn't get that far.</summary>
        public string GetEventId() => context.Items.TryGetValue(EventIdKey, out object? value) ? (string)value! : "(unknown)";
    }
}
