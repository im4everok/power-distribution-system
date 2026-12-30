using Dispatch.Application.ReceiveOperatorDecision;
using Dispatch.Domain.Dispatches;
using Dispatch.Functions.Workflows;

namespace Dispatch.UnitTests.Workflows;

public class DispatchWorkflowTests
{
    private static readonly DateTimeOffset ReceivedAt = new(2026, 1, 15, 12, 0, 0, TimeSpan.Zero);
    private static readonly CompanyAnswer Silence = CompanyAnswer.UnknownForNow("No answer within 5 seconds");
    private static readonly OperatorDecision Decision = OperatorDecision.Accept(30, "Kim", "Confirmed by phone");

    private readonly ReductionRequest request = new("evt-1", 50, ReceivedAt.AddHours(5), ReceivedAt.AddHours(7), ReceivedAt);

    [Fact]
    public async Task Run_AnswerAfterSilence_SendsTheSameInstructionUntilTheAnswerComes()
    {
        // Arrange
        var context = new FakeWorkflowContext(Silence, Silence, CompanyAnswer.Accept(50));

        // Act
        await DispatchWorkflow.Run(context, request);

        // Assert
        Assert.Equal(3, context.Sent.Count);
        Assert.Single(context.Sent.Distinct());
        Assert.Equal([1, 2], context.WaitsInSeconds);
        Assert.Equal(InstructionStatus.Accepted, context.Saved[^1].Answer.Status);
    }

    [Fact]
    public async Task Run_FirstTryGetsNoAnswer_SavesUnknownBeforeTheNextTry()
    {
        // Arrange
        var context = new FakeWorkflowContext(Silence, CompanyAnswer.Reject());

        // Act
        await DispatchWorkflow.Run(context, request);

        // Assert
        Assert.Equal(
            [InstructionStatus.Unknown, InstructionStatus.Rejected], context.Saved.Select(received => received.Answer.Status));
    }

    [Fact]
    public async Task Run_CompanyStaysSilent_GivesUpAfterFourTriesWithGrowingWaits()
    {
        // Arrange
        var context = new FakeWorkflowContext(Silence, Silence, Silence, Silence);
        context.Decide(Decision);

        // Act
        await DispatchWorkflow.Run(context, request);

        // Assert
        Assert.Equal(4, context.Sent.Count);
        Assert.Single(context.Sent.Distinct());
        Assert.Equal([1, 2, 4], context.WaitsInSeconds);
        Assert.All(context.Saved, received => Assert.Equal(InstructionStatus.Unknown, received.Answer.Status));
    }

    [Theory]
    [MemberData(nameof(AnswersThatEndTheSending))]
    public async Task Run_RepeatWouldNotHelp_SendsOnce(CompanyAnswer answer)
    {
        // Arrange
        var context = new FakeWorkflowContext(answer);
        context.Decide(Decision);

        // Act
        await DispatchWorkflow.Run(context, request);

        // Assert
        Assert.Single(context.Sent);
        Assert.Empty(context.WaitsInSeconds);
        Assert.Equal(answer, Assert.Single(context.Saved).Answer);
    }

    [Fact]
    public async Task Run_CompanyStaysSilent_WaitsForTheOperatorAndSavesTheDecision()
    {
        // Arrange
        var context = new FakeWorkflowContext(Silence, Silence, Silence, Silence);
        Task workflow = DispatchWorkflow.Run(context, request);
        Assert.False(workflow.IsCompleted);

        // Act
        context.Decide(Decision);
        await workflow;

        // Assert
        ReceivedOperatorDecision saved = Assert.Single(context.SavedDecisions);
        Assert.Equal(context.Sent[0].InstructionId, saved.InstructionId);
        Assert.Equal("evt-1", saved.EventId);
        Assert.Equal(Decision, saved.Decision);
        Assert.Equal(4, context.Sent.Count);
    }

    [Fact]
    public async Task Run_CompanyAnswersAfterTheOperatorDecided_IgnoresTheDecision()
    {
        // Arrange
        var context = new FakeWorkflowContext(Silence, CompanyAnswer.Accept(50));
        context.Decide(Decision);

        // Act
        await DispatchWorkflow.Run(context, request);

        // Assert
        Assert.Empty(context.SavedDecisions);
        Assert.Equal(CompanyAnswer.Accept(50), context.Saved[^1].Answer);
    }

    public static TheoryData<CompanyAnswer> AnswersThatEndTheSending() =>
    [
        CompanyAnswer.Accept(50),
        CompanyAnswer.Accept(30),
        CompanyAnswer.Reject(),
        CompanyAnswer.Unknown("The answer accepts 80 MW, but 50 MW was asked"),
    ];
}
