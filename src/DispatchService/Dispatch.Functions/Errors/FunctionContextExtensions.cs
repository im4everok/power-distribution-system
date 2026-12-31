using System.Globalization;
using Dispatch.Domain.Dispatches;
using Microsoft.Azure.Functions.Worker;

namespace Dispatch.Functions.Errors;

/// <summary>What the logs and the error handling need to know about a running function.</summary>
internal static class FunctionContextExtensions
{
    private const string EventIdKey = "EventId";

    extension(FunctionContext context)
    {
        /// <summary>Whether a message from Service Bus started the function, and not the workflow engine.</summary>
        public bool IsMessage => context.GetDeliveryCount() is not null;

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

        /// <summary>
        /// Returns how many times the message of this function was delivered, this time included, or <see langword="null"/> when
        /// the function doesn't handle a message.
        /// </summary>
        public int? GetDeliveryCount() =>
            context.BindingContext.BindingData.TryGetValue("DeliveryCount", out object? value)
            && int.TryParse(value?.ToString(), CultureInfo.InvariantCulture, out int count)
                ? count
                : null;
    }
}
