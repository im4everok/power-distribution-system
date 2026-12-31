using System.Text.Json;
using Dispatch.Functions.Errors;
using Dispatch.UnitTests.Fakes;
using Microsoft.Extensions.Logging;

namespace Dispatch.UnitTests.Errors;

public class MessageRetryMiddlewareTests
{
    private static readonly DateTimeOffset Start = new(2026, 1, 15, 12, 0, 0, TimeSpan.Zero);

    private readonly InstantTimeProvider clock = new(Start);
    private readonly FakeLogger<MessageRetryMiddleware> logger = new();

    [Fact]
    public async Task Invoke_FailureThatPasses_TriesAgainAfterTwoSecondsAndSucceeds()
    {
        // Arrange
        int tries = 0;

        // Act
        await CreateMiddleware().Invoke(
            new FakeFunctionContext(deliveryCount: 1),
            _ => ++tries < 3 ? throw new TimeoutException("Engine is down") : Task.CompletedTask);

        // Assert
        Assert.Equal(3, tries);
        Assert.Equal([TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(2)], clock.Waits);
        Assert.All(logger.Entries, entry => Assert.Equal(LogLevel.Warning, entry.Level));
    }

    [Theory]
    [InlineData(1, LogLevel.Error, "Event evt-1 is late")]
    [InlineData(2, LogLevel.Warning, "event evt-1 still fails in delivery 2 of 10")]
    [InlineData(9, LogLevel.Warning, "event evt-1 still fails in delivery 9 of 10")]
    [InlineData(10, LogLevel.Error, "Gave up the message for event evt-1 after 10 deliveries. It goes to the dead-letter queue")]
    public async Task Invoke_FailureThatStays_GivesTheMessageBackAfterThirtySecondsAndSaysWhatThatMeans(
        int delivery, LogLevel expectedLevel, string expectedText)
    {
        // Act
        Exception? exception = await Fail(new FakeFunctionContext(delivery));

        // Assert
        Assert.IsType<TimeoutException>(exception);
        Assert.Equal(TimeSpan.FromSeconds(30), clock.GetUtcNow() - Start);
        (LogLevel level, string text) = logger.Entries[^1];
        Assert.Equal(expectedLevel, level);
        Assert.Contains(expectedText, text, StringComparison.Ordinal);
        Assert.All(logger.Entries.SkipLast(1), entry => Assert.Equal(LogLevel.Warning, entry.Level));
    }

    [Fact]
    public async Task Invoke_EveryTryIsSlow_StillGivesTheMessageBackAfterThirtySeconds()
    {
        // Arrange
        int tries = 0;

        // Act
        await Record.ExceptionAsync(() => CreateMiddleware().Invoke(new FakeFunctionContext(deliveryCount: 1), _ =>
        {
            tries++;
            clock.Advance(TimeSpan.FromSeconds(10));
            throw new TimeoutException("Engine hangs");
        }));

        // Assert
        Assert.Equal(3, tries);
    }

    [Fact]
    public async Task Invoke_AppIsStopping_GivesTheMessageBackWithoutWaiting()
    {
        // Arrange
        var context = new FakeFunctionContext(deliveryCount: 5, new CancellationToken(canceled: true));

        // Act
        Exception? exception = await Fail(context);

        // Assert
        Assert.IsType<TimeoutException>(exception);
        Assert.Empty(clock.Waits);
        Assert.Empty(logger.Entries);
    }

    [Fact]
    public async Task Invoke_FunctionSucceeds_DoesNothing()
    {
        // Act
        await CreateMiddleware().Invoke(new FakeFunctionContext(deliveryCount: 1), _ => Task.CompletedTask);

        // Assert
        Assert.Empty(clock.Waits);
        Assert.Empty(logger.Entries);
    }

    [Fact]
    public void MaxDeliveries_ComparedWithEveryQueue_IsTheSame()
    {
        // Arrange
        string file = Path.Combine(Repository.Folder, "deploy", "servicebus-queues.json");
        using JsonDocument settings = JsonDocument.Parse(File.ReadAllText(file));

        // Act
        List<int> maxDeliveries =
        [
            .. settings.RootElement.GetProperty("UserConfig").GetProperty("Namespaces").EnumerateArray()
                .SelectMany(space => space.GetProperty("Queues").EnumerateArray())
                .Select(queue => queue.GetProperty("Properties").GetProperty("MaxDeliveryCount").GetInt32()),
        ];

        // Assert
        Assert.NotEmpty(maxDeliveries);
        Assert.All(maxDeliveries, count => Assert.Equal(MessageRetryMiddleware.MaxDeliveries, count));
    }

    private async Task<Exception?> Fail(FakeFunctionContext context)
    {
        context.SetEventId("evt-1");
        return await Record.ExceptionAsync(
            () => CreateMiddleware().Invoke(context, _ => throw new TimeoutException("Engine is down")));
    }

    private MessageRetryMiddleware CreateMiddleware() => new(clock, logger);
}
