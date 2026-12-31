using System.Net;
using Azure.Messaging.ServiceBus;
using Dispatch.IntegrationTests.Hosting;

namespace Dispatch.IntegrationTests;

public class MessageTests(RunningService service)
{
    private readonly string eventId = Guid.NewGuid().ToString();

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Receive_ValidMessage_CanBeReadBackLikeAnyOtherRequest()
    {
        // Act
        await service.Queue.SendRequest(eventId, amountMw: 12.345m);
        DispatchAnswer dispatch = await service.Client.WaitForStatus(eventId, "Completed");

        // Assert
        Assert.Equal(12.345m, dispatch.AmountMw);
        Assert.Equal(12.345m, dispatch.ConfirmedMw);
        Assert.Equal(new DateTimeOffset(2026, 1, 15, 17, 0, 0, TimeSpan.Zero), dispatch.StartTimeUtc);
        Assert.Equal(new DateTimeOffset(2026, 1, 15, 19, 0, 0, TimeSpan.Zero), dispatch.EndTimeUtc);
        Assert.Equal(["Requested", "InProgress", "Completed"], dispatch.History!.Select(entry => entry.NewStatus));
        await service.Workflows.WaitForOutput($"brings the request for event {eventId}, delivery 1", CancellationToken);
        await service.Workflows.WaitForOutput($"Dispatch {eventId} is Completed", CancellationToken);
    }

    [Fact]
    public async Task Receive_SameMessageTwiceAtOnce_GivesOneDispatch()
    {
        // Act
        await Task.WhenAll(service.Queue.SendRequest(eventId), service.Queue.SendRequest(eventId));
        await service.Workflows.WaitForOutput($"changed nothing: event {eventId} was already received", CancellationToken);

        // Assert
        await AssertOneDispatch(amountMw: 50);
    }

    [Fact]
    public async Task Receive_MessageForAnEventIdThatCameOverHttp_ChangesNothing()
    {
        // Arrange
        await service.Client.SendRequest(eventId, amountMw: 50);

        // Act
        await service.Queue.SendRequest(eventId, amountMw: 70);
        await service.Workflows.WaitForOutput($"changed nothing: event {eventId} was already received", CancellationToken);

        // Assert
        await AssertOneDispatch(amountMw: 50);
    }

    [Fact]
    public async Task Receive_HttpRequestForAnEventIdThatCameAsAMessage_IsRefused()
    {
        // Arrange
        await service.Queue.SendRequest(eventId, amountMw: 50);
        await service.Client.WaitForStatus(eventId, "Completed");

        // Act
        HttpStatusCode answer = await service.Client.SendRequest(eventId, amountMw: 70);

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, answer);
        await AssertOneDispatch(amountMw: 50);
    }

    [Fact]
    public async Task Receive_InvalidMessage_IsPutAsideAtOnceAndStartsNothing()
    {
        // Act
        await service.Queue.SendRequest(eventId, amountMw: 0);
        ServiceBusReceivedMessage deadLetter = await service.Queue.TakeDeadLetter(eventId);

        // Assert
        Assert.Equal("InvalidRequest", deadLetter.DeadLetterReason);
        Assert.StartsWith("amountMw: Required", deadLetter.DeadLetterErrorDescription, StringComparison.Ordinal);
        await service.Workflows.WaitForOutput($"for event {eventId} can never be processed", CancellationToken);
        Assert.Contains($"for event {eventId}, delivery 1", service.Workflows.Output, StringComparison.Ordinal);
        Assert.DoesNotContain($"for event {eventId}, delivery 2", service.Workflows.Output, StringComparison.Ordinal);
        using HttpResponseMessage response = await service.Client.GetAsync($"/api/dispatches/{eventId}", CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Receive_ValidMessageAfterAnUnreadableOne_IsStillProcessed()
    {
        // Arrange
        string unreadable = $"not json {eventId}";

        // Act
        await service.Queue.Send(unreadable);
        await service.Queue.SendRequest(eventId);

        // Assert
        await AssertOneDispatch(amountMw: 50);
        ServiceBusReceivedMessage deadLetter = await service.Queue.TakeDeadLetter(unreadable);
        Assert.Equal("UnreadableMessage", deadLetter.DeadLetterReason);
        await service.Workflows.WaitForOutput("UnreadableMessage. Not valid JSON", CancellationToken);
        Assert.DoesNotContain(unreadable, service.Workflows.Output, StringComparison.Ordinal);
    }

    private async Task AssertOneDispatch(decimal amountMw)
    {
        DispatchAnswer dispatch = await service.Client.WaitForStatus(eventId, "Completed");
        Assert.Equal(amountMw, dispatch.AmountMw);
        Assert.Equal(["Requested", "InProgress", "Completed"], dispatch.History!.Select(entry => entry.NewStatus));
        Assert.Single(dispatch.Instructions!);
    }
}
