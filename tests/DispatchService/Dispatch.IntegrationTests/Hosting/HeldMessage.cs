using Azure.Messaging.ServiceBus;

namespace Dispatch.IntegrationTests.Hosting;

/// <summary>A message that this test keeps away from the app until it gives it back.</summary>
internal sealed class HeldMessage : IAsyncDisposable
{
    // The queues of these tests lock a message for 10 seconds.
    private static readonly TimeSpan RenewInterval = TimeSpan.FromSeconds(3);

    private readonly ServiceBusReceiver receiver;
    private readonly ServiceBusReceivedMessage message;
    private readonly CancellationTokenSource stopping = new();
    private readonly Task renewing;

    /// <summary>Holds a message that this receiver has just taken.</summary>
    public HeldMessage(ServiceBusReceiver receiver, ServiceBusReceivedMessage message)
    {
        this.receiver = receiver;
        this.message = message;
        renewing = RenewLock();
    }

    /// <summary>Lets the app have the message, as its next delivery.</summary>
    public async Task GiveBack()
    {
        await StopRenewing();
        await receiver.AbandonMessageAsync(message, cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await StopRenewing();
        stopping.Dispose();
        await receiver.DisposeAsync();
    }

    private async Task StopRenewing()
    {
        await stopping.CancelAsync();
        await renewing;
    }

    private async Task RenewLock()
    {
        try
        {
            while (true)
            {
                await Task.Delay(RenewInterval, stopping.Token);
                await receiver.RenewMessageLockAsync(message, CancellationToken.None);
            }
        }
        catch (OperationCanceledException)
        {
            // The message was given back, or the test is over.
        }
    }
}
