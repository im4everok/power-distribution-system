using Azure.Messaging.ServiceBus;
using Microsoft.Azure.Functions.Worker;

namespace Dispatch.UnitTests.Fakes;

/// <summary>Remembers what a function told Service Bus to do with its message.</summary>
internal sealed class FakeMessageActions : ServiceBusMessageActions
{
    /// <summary>How many times a message was finished, so that it left the queue.</summary>
    public int Completed { get; private set; }

    /// <summary>The reason and the description of every message that was put aside.</summary>
    public List<(string? Reason, string? Description)> DeadLettered { get; } = [];

    /// <summary>When set, putting a message aside fails with it.</summary>
    public Exception? DeadLetterFailure { get; set; }

    public override Task CompleteMessageAsync(ServiceBusReceivedMessage message, CancellationToken cancellationToken = default)
    {
        Completed++;
        return Task.CompletedTask;
    }

    public override Task DeadLetterMessageAsync(
        ServiceBusReceivedMessage message,
        Dictionary<string, object>? propertiesToModify = null,
        string? deadLetterReason = null,
        string? deadLetterErrorDescription = null,
        CancellationToken cancellationToken = default)
    {
        if (DeadLetterFailure is not null)
        {
            throw DeadLetterFailure;
        }

        DeadLettered.Add((deadLetterReason, deadLetterErrorDescription));
        return Task.CompletedTask;
    }
}
