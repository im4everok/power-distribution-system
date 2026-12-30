using Azure.Messaging.ServiceBus;
using Dispatch.Application.ReceiveRequest;
using Dispatch.Domain.Dispatches;
using Dispatch.Functions.Errors;
using Dispatch.Functions.ReceiveRequest;
using Dispatch.UnitTests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;

namespace Dispatch.UnitTests.ReceiveRequest;

public class ChangeLoadTriggerTests
{
    private const string ValidMessage =
        """{"eventId":"evt-1","amountMw":12.345,"startTimeUtc":"2026-01-15T17:00:00Z","endTimeUtc":"2026-01-15T19:00:00Z"}""";

    private readonly FakeWorkflowEngine workflows = new();
    private readonly FakeFunctionContext context = new();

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
    public async Task Run_SameMessageAgain_EndsNormallySoThatItLeavesTheQueue()
    {
        // Arrange
        await Run(ValidMessage);

        // Act
        Exception? exception = await Record.ExceptionAsync(() => Run(ValidMessage));

        // Assert
        Assert.Null(exception);
        Assert.Single(workflows.Started);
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
    public async Task Run_InvalidRequest_FailsWithTheWrongFieldsAndStartsNothing(string body, params string[] wrongFields)
    {
        // Act
        Exception? exception = await Record.ExceptionAsync(() => Run(body));

        // Assert
        InvalidDataException error = Assert.IsType<InvalidDataException>(exception);
        Assert.All(wrongFields, field => Assert.Contains($"{field}:", error.Message, StringComparison.Ordinal));
        Assert.Empty(workflows.Started);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("""{"eventId":"evt-1","amountMw":"a lot"}""")]
    public async Task Run_UnreadableMessage_FailsWithoutRepeatingItsContent(string body)
    {
        // Act
        Exception? exception = await Record.ExceptionAsync(() => Run(body));

        // Assert
        InvalidDataException error = Assert.IsType<InvalidDataException>(exception);
        Assert.StartsWith("Message 42 isn't valid JSON", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("a lot", error.ToString(), StringComparison.Ordinal);
        Assert.Empty(workflows.Started);
    }

    [Fact]
    public async Task Run_EventIdWithALineBreak_IsNotUsedInTheLog()
    {
        // Act
        await Record.ExceptionAsync(() => Run(ValidMessage.Replace("evt-1", @"evt-1\nfake line", StringComparison.Ordinal)));

        // Assert
        Assert.Equal("(unknown)", context.GetEventId());
    }

    private Task Run(string body)
    {
        var handler = new ReceiveRequestHandler(workflows, TimeProvider.System);
        var trigger = new ChangeLoadTrigger(handler, NullLogger<ChangeLoadTrigger>.Instance);
        ServiceBusReceivedMessage message =
            ServiceBusModelFactory.ServiceBusReceivedMessage(BinaryData.FromString(body), sequenceNumber: 42);

        return trigger.Run(message, context, TestContext.Current.CancellationToken);
    }
}
