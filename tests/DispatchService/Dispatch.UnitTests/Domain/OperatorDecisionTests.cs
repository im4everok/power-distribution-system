using Dispatch.Domain.Dispatches;

namespace Dispatch.UnitTests.Domain;

public class OperatorDecisionTests
{
    private static readonly DateTimeOffset ReceivedAt = new(2026, 1, 15, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset AnsweredAt = ReceivedAt.AddSeconds(2);
    private static readonly DateTimeOffset DecidedAt = ReceivedAt.AddMinutes(10);

    private readonly Guid instructionId = Guid.NewGuid();
    private readonly ReductionDispatch dispatch = ReductionDispatch.Create(
        new ReductionRequest("evt-1", 50, ReceivedAt.AddHours(5), ReceivedAt.AddHours(7), ReceivedAt));

    [Theory]
    [InlineData(50, DispatchStatus.Completed)]
    [InlineData(30, DispatchStatus.PartiallyCompleted)]
    public void RecordOperatorDecision_Accepted_EndsTheDispatchAndRecordsWhoWhenAndWhy(
        int confirmedMw, DispatchStatus expectedStatus)
    {
        // Arrange
        SendWithAnswer(CompanyAnswer.Unknown("No answer"));

        // Act
        bool isRecorded = dispatch.RecordOperatorDecision(
            instructionId, OperatorDecision.Accept(confirmedMw, "Kim", "Confirmed by phone"), DecidedAt);

        // Assert
        Assert.True(isRecorded);
        Assert.Equal(expectedStatus, dispatch.Status);
        Assert.Equal(confirmedMw, dispatch.ConfirmedMw);
        StatusChange<InstructionStatus> change = dispatch.Instructions[0].History[^1];
        Assert.Equal(InstructionStatus.Unknown, change.OldStatus);
        Assert.Equal(InstructionStatus.Accepted, change.NewStatus);
        Assert.Equal(DecidedAt, change.ChangedAtUtc);
        Assert.Equal("Operator Kim", change.ChangedBy);
        Assert.Equal("Confirmed by phone", change.Reason);
    }

    [Fact]
    public void RecordOperatorDecision_Rejected_FailsTheDispatch()
    {
        // Arrange
        SendWithAnswer(CompanyAnswer.Unknown("No answer"));

        // Act
        dispatch.RecordOperatorDecision(instructionId, OperatorDecision.Reject("Kim", "They did nothing"), DecidedAt);

        // Assert
        Assert.Equal(DispatchStatus.Failed, dispatch.Status);
        Assert.Equal(InstructionStatus.Rejected, dispatch.Instructions[0].Status);
        Assert.Equal(0, dispatch.ConfirmedMw);
    }

    [Fact]
    public void RecordOperatorDecision_SameDecisionAgain_ChangesNothing()
    {
        // Arrange
        OperatorDecision decision = OperatorDecision.Accept(30, "Kim", "Confirmed by phone");
        SendWithAnswer(CompanyAnswer.Unknown("No answer"));
        dispatch.RecordOperatorDecision(instructionId, decision, DecidedAt);

        // Act
        bool isRecorded = dispatch.RecordOperatorDecision(instructionId, decision, DecidedAt);

        // Assert
        Assert.False(isRecorded);
        Assert.Equal(3, dispatch.Instructions[0].History.Count);
        Assert.Equal(3, dispatch.History.Count);
    }

    [Fact]
    public void RecordOperatorDecision_CompanyAlreadyAnswered_IsRefusedAndChangesNothing()
    {
        // Arrange
        SendWithAnswer(CompanyAnswer.Accept(50));

        // Act
        Exception? exception = Record.Exception(
            () => dispatch.RecordOperatorDecision(instructionId, OperatorDecision.Reject("Kim", "They did nothing"), DecidedAt));

        // Assert
        Assert.IsType<InvalidOperationException>(exception);
        Assert.Equal(50, dispatch.ConfirmedMw);
        Assert.Equal(DispatchStatus.Completed, dispatch.Status);
    }

    [Fact]
    public void RecordOperatorDecision_NoAnswerRecordedYet_IsRefused()
    {
        // Arrange
        dispatch.RecordSentInstruction(instructionId, "company-a", 50, ReceivedAt);

        // Act
        Exception? exception = Record.Exception(
            () => dispatch.RecordOperatorDecision(instructionId, OperatorDecision.Accept(50, "Kim", "By phone"), DecidedAt));

        // Assert
        Assert.IsType<InvalidOperationException>(exception);
        Assert.Equal(InstructionStatus.Sent, dispatch.Instructions[0].Status);
    }

    private void SendWithAnswer(CompanyAnswer answer)
    {
        dispatch.RecordSentInstruction(instructionId, "company-a", 50, ReceivedAt);
        dispatch.RecordAnswer(instructionId, answer, AnsweredAt);
    }
}
