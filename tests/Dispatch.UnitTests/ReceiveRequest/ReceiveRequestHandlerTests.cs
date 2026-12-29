using Dispatch.Application.ReceiveRequest;
using Dispatch.Domain.Dispatches;
using Dispatch.UnitTests.Fakes;

namespace Dispatch.UnitTests.ReceiveRequest;

public class ReceiveRequestHandlerTests
{
    private static readonly DateTime Start = new(2026, 1, 15, 17, 0, 0, DateTimeKind.Utc);
    private static readonly RequestInput ValidInput = new("evt-1", 50, Start, Start.AddHours(2));

    private readonly FakeWorkflowEngine workflows = new();

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Handle_ValidRequest_StartsItsWorkflow()
    {
        // Arrange
        DateTimeOffset before = DateTimeOffset.UtcNow;

        // Act
        ReceiveRequestResult result = await Handle(ValidInput);

        // Assert
        Assert.Equal(new ReceiveRequestResult.Received("evt-1"), result);
        ReductionRequest started = Assert.Single(workflows.Started);
        Assert.Equal("evt-1", started.EventId);
        Assert.Equal(50, started.AmountMw);
        Assert.InRange(started.ReceivedAtUtc, before, DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task Handle_InvalidRequest_NamesTheErrorAndStartsNothing()
    {
        // Act
        ReceiveRequestResult result = await Handle(ValidInput with { AmountMw = 0 });

        // Assert
        Assert.Equal(["amountMw"], Assert.IsType<ReceiveRequestResult.Invalid>(result).Errors.Keys);
        Assert.Empty(workflows.Started);
    }

    [Fact]
    public async Task Handle_EventIdUsedBefore_SaysSoAndChangesNothing()
    {
        // Arrange
        await Handle(ValidInput);

        // Act
        ReceiveRequestResult result = await Handle(ValidInput with { AmountMw = 70 });

        // Assert
        Assert.Equal(new ReceiveRequestResult.AlreadyReceived("evt-1"), result);
        Assert.Equal(50, Assert.Single(workflows.Started).AmountMw);
    }

    private Task<ReceiveRequestResult> Handle(RequestInput input) =>
        new ReceiveRequestHandler(workflows, TimeProvider.System).Handle(input, CancellationToken);
}
