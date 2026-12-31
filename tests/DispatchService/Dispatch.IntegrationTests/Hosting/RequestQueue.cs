using System.Text.Json;
using Azure.Messaging.ServiceBus;

namespace Dispatch.IntegrationTests.Hosting;

/// <summary>The queue that brings requests to one <see cref="DispatchService"/>, used as another service would.</summary>
internal sealed class RequestQueue : IAsyncDisposable
{
    // The emulator accepts only this key, and it is the same for everyone.
    private const string EmulatorConnectionString =
        "Endpoint=sb://127.0.0.1;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=SAS_KEY_VALUE;" +
        "UseDevelopmentEmulator=true;";

    private static readonly TimeSpan DeadLetterTimeout = TimeSpan.FromSeconds(60);

    private readonly ServiceBusClient client = new(EmulatorConnectionString);
    private readonly string name;

    /// <summary>Connects to the queue of the service that uses this task hub.</summary>
    public RequestQueue(string taskHub)
    {
        name = GetName(taskHub);
    }

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    /// <summary>Every task hub has its own queue, so that the services in these tests don't take each other's messages.</summary>
    public static string GetName(string taskHub) => $"change-load-{taskHub}";

    /// <summary>Sends a valid request. The JSON is written out here, so that a change in the contract is noticed.</summary>
    public Task SendRequest(string eventId, decimal amountMw = 50) =>
        Send(JsonSerializer.Serialize(
            new { eventId, amountMw, startTimeUtc = "2026-01-15T17:00:00Z", endTimeUtc = "2026-01-15T19:00:00Z" }));

    /// <summary>Sends any text as a message.</summary>
    public async Task Send(string body)
    {
        await using ServiceBusSender sender = client.CreateSender(name);
        await sender.SendMessageAsync(new ServiceBusMessage(body), CancellationToken);
    }

    /// <summary>
    /// Takes the only message in the queue and gives it back, until it was delivered this many times. Then holds it, so that the
    /// app gets one of the deliveries after that.
    /// </summary>
    public async Task<HeldMessage> UseUpDeliveries(int count)
    {
        ServiceBusReceiver receiver = client.CreateReceiver(name);

        while (true)
        {
            ServiceBusReceivedMessage message = await receiver.ReceiveMessageAsync(cancellationToken: CancellationToken)
                ?? throw new InvalidOperationException($"The queue {name} is empty.");

            if (message.DeliveryCount >= count)
            {
                return new HeldMessage(receiver, message);
            }

            await receiver.AbandonMessageAsync(message, cancellationToken: CancellationToken);
        }
    }

    /// <summary>
    /// Waits until a message with this text was given up and put aside, and takes it out. Fails when that takes too long.
    /// </summary>
    public async Task<ServiceBusReceivedMessage> TakeDeadLetter(string text)
    {
        var options = new ServiceBusReceiverOptions
        {
            SubQueue = SubQueue.DeadLetter,
            ReceiveMode = ServiceBusReceiveMode.ReceiveAndDelete,
        };
        await using ServiceBusReceiver receiver = client.CreateReceiver(name, options);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(CancellationToken);
        timeout.CancelAfter(DeadLetterTimeout);

        while (true)
        {
            ServiceBusReceivedMessage? message = await receiver.ReceiveMessageAsync(cancellationToken: timeout.Token);
            if (message?.Body.ToString().Contains(text, StringComparison.Ordinal) == true)
            {
                return message;
            }
        }
    }

    /// <inheritdoc/>
    public ValueTask DisposeAsync() => client.DisposeAsync();
}
