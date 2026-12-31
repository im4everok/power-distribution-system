using Azure.Core.Amqp;
using Azure.Messaging.ServiceBus;
using Dispatch.Application.ReceiveRequest;
using Dispatch.Domain.Dispatches;
using Dispatch.Functions.Errors;
using Dispatch.Functions.ReceiveRequest;
using Dispatch.UnitTests.Fakes;
using Microsoft.Extensions.Logging;

namespace Dispatch.UnitTests.ReceiveRequest;

public class ChangeLoadTriggerTests
{
    private const string ValidMessage =
        """{"eventId":"evt-1","amountMw":12.345,"startTimeUtc":"2026-01-15T17:00:00Z","endTimeUtc":"2026-01-15T19:00:00Z"}""";

    private static readonly DateTimeOffset SentAt = new(2026, 1, 15, 12, 0, 0, TimeSpan.Zero);

    private readonly InstantTimeProvider clock = new(SentAt);
    private readonly FakeWorkflowEngine workflows = new();
    private readonly FakeFunctionContext context = new(deliveryCount: 1);
    private readonly FakeMessageActions messageActions = new();
    private readonly FakeLogger<ChangeLoadTrigger> logger = new();

    [Fact]
    public async Task Run_ValidMessage_StartsTheWorkflowWithEveryField()
    {
        // Act
        await Run(ValidMessage);

        // Assert
        ReductionRequest started = Assert.Single(workflows.Started);
        Assert.Equal("evt-1", started.EventId);
        Assert.Equal(12.345m, started.AmountMw);
        Assert.Equal(new DateTimeOffset(2026, 1, 15, 17, 0, 0, TimeSpan.Zero), started.StartTimeUtc);
        Assert.Equal(new DateTimeOffset(2026, 1, 15, 19, 0, 0, TimeSpan.Zero), started.EndTimeUtc);
        Assert.Equal("evt-1", context.GetEventId());
        Assert.Equal(1, messageActions.Completed);
        Assert.Empty(messageActions.DeadLettered);
    }

    [Theory]
    [InlineData(30, false)]
    [InlineData(31, true)]
    public async Task Run_MessageWaitedInTheQueue_ReportsWhenTheInstructionIsLate(int ageSeconds, bool isReported)
    {
        // Arrange
        clock.Advance(TimeSpan.FromSeconds(ageSeconds));

        // Act
        await Run(ValidMessage);

        // Assert
        Assert.Single(workflows.Started);
        Assert.Equal(1, messageActions.Completed);
        Assert.Equal(
            isReported,
            logger.Entries.Exists(entry => entry.Level == LogLevel.Error
                && entry.Text.StartsWith("Event evt-1 is late: its workflow started 31 seconds", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Run_FieldThatThisVersionDoesNotKnow_IsIgnored()
    {
        // Act
        await Run(ValidMessage.Replace("{", """{"addedLater":1,""", StringComparison.Ordinal));

        // Assert
        Assert.Single(workflows.Started);
    }

    [Fact]
    public async Task Run_SameMessageAgain_LeavesTheQueueAndStartsNothing()
    {
        // Arrange
        await Run(ValidMessage);

        // Act
        await Run(ValidMessage);

        // Assert
        Assert.Single(workflows.Started);
        Assert.Equal(2, messageActions.Completed);
        Assert.Empty(messageActions.DeadLettered);
    }

    [Theory]
    [InlineData("{}", "eventId", "amountMw", "startTimeUtc", "endTimeUtc")]
    [InlineData("null", "eventId", "amountMw", "startTimeUtc", "endTimeUtc")]
    [InlineData(
        """{"eventId":"evt-1","amountMw":-7,"startTimeUtc":"2026-01-15T17:00:00Z","endTimeUtc":"2026-01-15T19:00:00Z"}""",
        "amountMw")]
    [InlineData(
        """{"eventId":"evt-1","amountMw":50,"startTimeUtc":"2026-01-15T17:00:00","endTimeUtc":"2026-01-15T19:00:00Z"}""",
        "startTimeUtc")]
    public async Task Run_InvalidRequest_IsPutAsideAtOnceWithTheWrongFields(string body, params string[] wrongFields)
    {
        // Act
        await Run(body);

        // Assert
        string description = AssertPutAside("InvalidRequest");
        Assert.All(wrongFields, field => Assert.Contains($"{field}:", description, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("", 0)]
    [InlineData("not json", 1)]
    [InlineData("""{"eventId":"evt-1","amountMw":"secret"}""", 38)]
    [InlineData("""{"secret\nline":{"x":nope}}""", 22)]
    public async Task Run_UnreadableMessage_IsPutAsideAtOnceWithoutRepeatingItsContent(string body, int position)
    {
        // Act
        await Run(body);

        // Assert
        string description = AssertPutAside("UnreadableMessage");
        Assert.EndsWith($"at line 1, position {position}.", description, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Run_TextThatIsNotUtf8_IsPutAsideAtOnce()
    {
        // Act
        await Run(BinaryData.FromBytes([.. "{\"eventId\":\""u8, 0xFF, 0xFE, .. "\"}"u8]));

        // Assert
        AssertPutAside("UnreadableMessage");
    }

    [Fact]
    public async Task Run_MessageWithoutABodyOfBytes_IsPutAsideAtOnce()
    {
        // Arrange: some senders, such as Java's JMS, use a kind of body that Service Bus can't return as bytes.
        var message = new AmqpAnnotatedMessage(AmqpMessageBody.FromValue(ValidMessage));

        // Act
        await Run(ServiceBusReceivedMessage.FromAmqpMessage(message, BinaryData.FromBytes(Guid.NewGuid().ToByteArray())));

        // Assert
        AssertPutAside("UnreadableMessage");
    }

    [Fact]
    public async Task Run_PuttingTheMessageAsideFails_PassesThatOnAndDoesNotReportItAsMoved()
    {
        // Arrange
        messageActions.DeadLetterFailure = new TimeoutException("Service Bus doesn't answer");

        // Act
        Exception? exception = await Record.ExceptionAsync(() => Run("not json"));

        // Assert
        Assert.Same(messageActions.DeadLetterFailure, exception);
        Assert.Equal(0, messageActions.Completed);
        Assert.DoesNotContain(logger.Entries, entry => entry.Level >= LogLevel.Error);
    }

    [Fact]
    public async Task Run_WorkflowEngineFails_NeitherFinishesTheMessageNorPutsItAside()
    {
        // Arrange
        workflows.Failure = new TimeoutException("The engine doesn't answer");

        // Act
        Exception? exception = await Record.ExceptionAsync(() => Run(ValidMessage));

        // Assert
        Assert.Same(workflows.Failure, exception);
        Assert.Equal(0, messageActions.Completed);
        Assert.Empty(messageActions.DeadLettered);
        Assert.DoesNotContain(logger.Entries, entry => entry.Level >= LogLevel.Error);
    }

    [Fact]
    public async Task Run_EventIdWithALineBreak_IsNotUsedInTheLog()
    {
        // Act
        await Run(ValidMessage.Replace("evt-1", @"evt-1\nfake line", StringComparison.Ordinal));

        // Assert
        Assert.Equal("(unknown)", context.GetEventId());
        Assert.All(logger.Entries, entry => Assert.DoesNotContain("fake line", entry.Text, StringComparison.Ordinal));
    }

    private string AssertPutAside(string expectedReason)
    {
        (string? reason, string? description) = Assert.Single(messageActions.DeadLettered);
        Assert.Equal(expectedReason, reason);
        Assert.Equal(0, messageActions.Completed);
        Assert.Empty(workflows.Started);

        string error = Assert.Single(logger.Entries, entry => entry.Level == LogLevel.Error).Text;
        Assert.Contains($"{expectedReason}. {description}", error, StringComparison.Ordinal);
        Assert.All(logger.Entries, entry => Assert.DoesNotContain("secret", entry.Text, StringComparison.Ordinal));
        return description!;
    }

    private Task Run(string body) => Run(BinaryData.FromString(body));

    private Task Run(BinaryData body) =>
        Run(ServiceBusModelFactory.ServiceBusReceivedMessage(body, sequenceNumber: 42, enqueuedTime: SentAt));

    private Task Run(ServiceBusReceivedMessage message)
    {
        var handler = new ReceiveRequestHandler(workflows, clock);
        var trigger = new ChangeLoadTrigger(handler, clock, logger);
        return trigger.Run(message, messageActions, context, TestContext.Current.CancellationToken);
    }
}
