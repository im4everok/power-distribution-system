using System.Text.Json;
using Azure.Messaging.ServiceBus;
using Dispatch.Application.ReceiveRequest;
using Dispatch.Contracts;
using Dispatch.Functions.Errors;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace Dispatch.Functions.ReceiveRequest;

/// <summary>Takes a request that arrives as a message, with the same checks as one over HTTP.</summary>
public sealed class ChangeLoadTrigger(ReceiveRequestHandler handler, ILogger<ChangeLoadTrigger> logger)
{
    /// <summary>
    /// The message leaves the queue only when this method ends without an exception. Otherwise it is delivered again, so the
    /// same message can arrive twice.
    /// </summary>
    /// <exception cref="InvalidDataException">The message can't be read, or something in the request is wrong.</exception>
    [Function(nameof(ChangeLoadTrigger))]
    public async Task Run(
        [ServiceBusTrigger("%ChangeLoadQueueName%", Connection = "ServiceBusConnectionString")] ServiceBusReceivedMessage message,
        FunctionContext context,
        CancellationToken cancellationToken)
    {
        RequestInput input = ReadRequest(message);
        context.SetEventId(input.EventId);

        logger.LogInformation(
            "Message {SequenceNumber} brings the request for event {EventId}, delivery {DeliveryCount}",
            message.SequenceNumber,
            context.GetEventId(),
            message.DeliveryCount);

        ReceiveRequestResult result = await handler.Handle(input, cancellationToken);

        if (result is ReceiveRequestResult.Invalid invalid)
        {
            throw new InvalidDataException(
                $"The request in message {message.SequenceNumber} is invalid. {Describe(invalid.Errors)}");
        }

        if (result is ReceiveRequestResult.AlreadyReceived repeated)
        {
            logger.LogInformation(
                "Message {SequenceNumber} changed nothing: event {EventId} was already received",
                message.SequenceNumber,
                repeated.EventId);
        }
    }

    private static RequestInput ReadRequest(ServiceBusReceivedMessage message)
    {
        try
        {
            // A missing field gets its default value here, which the handler then refuses.
            ChangeLoad? body = message.Body.ToObjectFromJson<ChangeLoad>(JsonSerializerOptions.Web);

            return body is null
                ? RequestInput.Empty
                : new RequestInput(body.EventId, body.AmountMw, body.StartTimeUtc, body.EndTimeUtc);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException(
                $"Message {message.SequenceNumber} isn't valid JSON, or has a value of the wrong type " +
                $"at {exception.Path ?? "$"}.",
                exception);
        }
    }

    private static string Describe(IReadOnlyDictionary<string, string[]> errors) =>
        string.Join(" ", errors.Select(error => $"{error.Key}: {string.Join(" ", error.Value)}"));
}
