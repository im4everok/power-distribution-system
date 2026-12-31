using System.Text.Json;
using Azure.Messaging.ServiceBus;
using Dispatch.Application.ReceiveRequest;
using Dispatch.Contracts;
using Dispatch.Domain.Dispatches;
using Dispatch.Functions.Errors;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace Dispatch.Functions.ReceiveRequest;

/// <summary>Takes a request that arrives as a message, with the same checks as one over HTTP.</summary>
public sealed class ChangeLoadTrigger(
    ReceiveRequestHandler handler, TimeProvider clock, ILogger<ChangeLoadTrigger> logger)
{
    /// <summary>
    /// Finishes the message once its workflow is started, and puts a message that can never work aside at once. After any other
    /// failure it is delivered again, so the same message can arrive twice.
    /// </summary>
    [Function(nameof(ChangeLoadTrigger))]
    public async Task Run(
        [ServiceBusTrigger(
            "%ChangeLoadQueueName%", Connection = "ServiceBusConnectionString", AutoCompleteMessages = false)]
        ServiceBusReceivedMessage message,
        ServiceBusMessageActions messageActions,
        FunctionContext context,
        CancellationToken cancellationToken)
    {
        RequestInput input;
        try
        {
            input = ReadRequest(message);
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException)
        {
            await PutAside("UnreadableMessage", DescribeUnreadable(exception));
            return;
        }

        context.SetEventId(input.EventId);
        logger.LogInformation(
            "Message {SequenceNumber} brings the request for event {EventId}, delivery {DeliveryCount}",
            message.SequenceNumber,
            context.GetEventId(),
            message.DeliveryCount);

        ReceiveRequestResult result = await handler.Handle(input, cancellationToken);

        if (result is ReceiveRequestResult.Invalid invalid)
        {
            await PutAside("InvalidRequest", DescribeInvalid(invalid.Errors));
            return;
        }

        if (result is ReceiveRequestResult.AlreadyReceived repeated)
        {
            logger.LogInformation(
                "Message {SequenceNumber} changed nothing: event {EventId} was already received",
                message.SequenceNumber,
                repeated.EventId);
        }

        if (result is ReceiveRequestResult.Received received)
        {
            ReportWhenLate(received.EventId, clock.GetUtcNow() - message.EnqueuedTime);
        }

        await messageActions.CompleteMessageAsync(message, cancellationToken);

        async Task PutAside(string reason, string description)
        {
            await messageActions.DeadLetterMessageAsync(
                message,
                deadLetterReason: reason,
                deadLetterErrorDescription: description,
                cancellationToken: cancellationToken);

            logger.LogError(
                "Message {SequenceNumber} for event {EventId} can never be processed, and was moved to the dead-letter queue: " +
                "{Reason}. {Description}",
                message.SequenceNumber,
                context.GetEventId(),
                reason,
                description);
        }
    }

    // The message may have waited while this app or the workflow engine was down.
    private void ReportWhenLate(string eventId, TimeSpan age)
    {
        if (age > ReductionRequest.InstructionTimeLimit)
        {
            logger.LogError(
                "Event {EventId} is late: its workflow started {AgeSeconds:0} seconds after the message was sent, and an " +
                "instruction has to arrive within {LimitSeconds} seconds",
                eventId,
                age.TotalSeconds,
                ReductionRequest.InstructionTimeLimit.TotalSeconds);
        }
    }

    private static RequestInput ReadRequest(ServiceBusReceivedMessage message)
    {
        // A missing field gets its default value here, which the handler then refuses.
        ChangeLoad? body = message.Body.ToObjectFromJson<ChangeLoad>(JsonSerializerOptions.Web);

        return body is null
            ? RequestInput.Empty
            : new RequestInput(body.EventId, body.AmountMw, body.StartTimeUtc, body.EndTimeUtc);
    }

    // The text and the path of a JsonException can repeat what is in the message, so only the position is used.
    private static string DescribeUnreadable(Exception exception) => exception is JsonException json
        ? $"Not valid JSON, or a value of the wrong type, at line {json.LineNumber + 1}, position {json.BytePositionInLine}."
        : "The body isn't sent as bytes.";

    private static string DescribeInvalid(IReadOnlyDictionary<string, string[]> errors) =>
        string.Join(" ", errors.Select(error => $"{error.Key}: {string.Join(" ", error.Value)}"));
}
