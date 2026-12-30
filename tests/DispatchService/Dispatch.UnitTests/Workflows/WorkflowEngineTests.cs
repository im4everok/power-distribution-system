using Dispatch.Application.Abstractions;
using Dispatch.Domain.Dispatches;
using Dispatch.Infrastructure.Workflows;
using Dispatch.UnitTests.Fakes;
using Microsoft.DurableTask.Client;

namespace Dispatch.UnitTests.Workflows;

public class WorkflowEngineTests
{
    private readonly Guid instructionId = Guid.NewGuid();

    [Fact]
    public async Task SendOperatorDecision_WorkflowRuns_SendsTheEventThatItWaitsFor()
    {
        // Arrange
        await using var client = new FakeDurableTaskClient(OrchestrationRuntimeStatus.Running);

        // Act
        bool isSent = await SendOperatorDecision(client);

        // Assert
        Assert.True(isSent);
        Assert.Equal([$"OperatorDecision-{instructionId}"], client.Events);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(OrchestrationRuntimeStatus.Completed)]
    [InlineData(OrchestrationRuntimeStatus.Failed)]
    [InlineData(OrchestrationRuntimeStatus.Terminated)]
    public async Task SendOperatorDecision_WorkflowHasStopped_SaysSoInsteadOfLosingTheDecision(OrchestrationRuntimeStatus? status)
    {
        // Arrange
        await using var client = new FakeDurableTaskClient(status);

        // Act
        bool isSent = await SendOperatorDecision(client);

        // Assert
        Assert.False(isSent);
        Assert.Empty(client.Events);
    }

    [Theory]
    [InlineData(null, WorkflowState.NotFound)]
    [InlineData(OrchestrationRuntimeStatus.Pending, WorkflowState.Started)]
    [InlineData(OrchestrationRuntimeStatus.Running, WorkflowState.Started)]
    [InlineData(OrchestrationRuntimeStatus.Failed, WorkflowState.Failed)]
    public async Task FindState_StatusOfTheEngine_IsTranslated(OrchestrationRuntimeStatus? status, WorkflowState expected)
    {
        // Arrange
        await using var client = new FakeDurableTaskClient(status);

        // Act
        WorkflowState state = await new WorkflowEngine(client).FindState("evt-1", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(expected, state);
    }

    private Task<bool> SendOperatorDecision(FakeDurableTaskClient client) => new WorkflowEngine(client).SendOperatorDecision(
        "evt-1", instructionId, OperatorDecision.Reject("Kim", "They did nothing"), TestContext.Current.CancellationToken);
}
