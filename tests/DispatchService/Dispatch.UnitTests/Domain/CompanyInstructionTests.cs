using Dispatch.Domain.Dispatches;

namespace Dispatch.UnitTests.Domain;

public class CompanyInstructionTests
{
    private const string Company = "company-a";

    private static readonly DateTimeOffset ReceivedAt = new(2026, 1, 15, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset SentAt = ReceivedAt.AddSeconds(1);
    private static readonly DateTimeOffset AnsweredAt = ReceivedAt.AddSeconds(2);

    private readonly Guid instructionId = Guid.NewGuid();
    private readonly ReductionDispatch dispatch = ReductionDispatch.Create(
        new ReductionRequest("evt-1", 50, ReceivedAt.AddHours(5), ReceivedAt.AddHours(7), ReceivedAt));

    [Fact]
    public void RecordSentInstruction_NewDispatch_IsInProgressWithOneSentInstruction()
    {
        // Act
        bool isRecorded = dispatch.RecordSentInstruction(instructionId, Company, 50, SentAt);

        // Assert
        Assert.True(isRecorded);
        Assert.Equal(DispatchStatus.InProgress, dispatch.Status);
        CompanyInstruction instruction = Assert.Single(dispatch.Instructions);
        Assert.Equal(instructionId, instruction.InstructionId);
        Assert.Equal(Company, instruction.Company);
        Assert.Equal(50, instruction.AmountMw);
        Assert.Equal(0, instruction.ConfirmedMw);
        Assert.Equal(InstructionStatus.Sent, instruction.Status);
        StatusChange<InstructionStatus> change = Assert.Single(instruction.History);
        Assert.Null(change.OldStatus);
        Assert.Equal(SentAt, change.ChangedAtUtc);
    }

    [Fact]
    public void RecordSentInstruction_SameInstructionAgain_ChangesNothing()
    {
        // Arrange
        dispatch.RecordSentInstruction(instructionId, Company, 50, SentAt);

        // Act
        bool isRecorded = dispatch.RecordSentInstruction(instructionId, Company, 50, SentAt);

        // Assert
        Assert.False(isRecorded);
        Assert.Single(dispatch.Instructions);
        Assert.Equal(2, dispatch.History.Count);
    }

    [Fact]
    public void RecordSentInstruction_OtherInstructionForSameDispatch_IsRefused()
    {
        // Arrange
        dispatch.RecordSentInstruction(instructionId, Company, 50, SentAt);

        // Act
        Exception? exception =
            Record.Exception(() => dispatch.RecordSentInstruction(Guid.NewGuid(), Company, 50, SentAt));

        // Assert
        Assert.IsType<InvalidOperationException>(exception);
        Assert.Single(dispatch.Instructions);
    }

    [Theory]
    [InlineData(50, DispatchStatus.Completed)]
    [InlineData(30, DispatchStatus.PartiallyCompleted)]
    public void RecordAnswer_Accepted_FinishesTheDispatch(int acceptedMw, DispatchStatus expectedStatus)
    {
        // Arrange
        dispatch.RecordSentInstruction(instructionId, Company, 50, SentAt);

        // Act
        bool isRecorded = dispatch.RecordAnswer(instructionId, CompanyAnswer.Accept(acceptedMw), AnsweredAt);

        // Assert
        Assert.True(isRecorded);
        Assert.Equal(expectedStatus, dispatch.Status);
        Assert.Equal(acceptedMw, dispatch.ConfirmedMw);
        CompanyInstruction instruction = Assert.Single(dispatch.Instructions);
        Assert.Equal(InstructionStatus.Accepted, instruction.Status);
        Assert.Equal(Company, instruction.History[^1].ChangedBy);
        Assert.Equal(AnsweredAt, instruction.History[^1].ChangedAtUtc);
    }

    [Fact]
    public void RecordAnswer_Rejected_FailsTheDispatch()
    {
        // Arrange
        dispatch.RecordSentInstruction(instructionId, Company, 50, SentAt);

        // Act
        dispatch.RecordAnswer(instructionId, CompanyAnswer.Reject(), AnsweredAt);

        // Assert
        Assert.Equal(DispatchStatus.Failed, dispatch.Status);
        Assert.Equal(0, dispatch.ConfirmedMw);
        Assert.Equal(InstructionStatus.Rejected, dispatch.Instructions[0].Status);
    }

    [Fact]
    public void RecordAnswer_Unknown_KeepsTheDispatchOpenAndCountsAsZero()
    {
        // Arrange
        dispatch.RecordSentInstruction(instructionId, Company, 50, SentAt);

        // Act
        dispatch.RecordAnswer(instructionId, CompanyAnswer.Unknown("No answer within 5 seconds"), AnsweredAt);

        // Assert
        Assert.Equal(DispatchStatus.InProgress, dispatch.Status);
        Assert.Equal(0, dispatch.ConfirmedMw);
        Assert.Equal(InstructionStatus.Unknown, dispatch.Instructions[0].Status);
        Assert.Equal("No answer within 5 seconds", dispatch.Instructions[0].History[^1].Reason);
    }

    [Fact]
    public void RecordAnswer_AcceptedAfterUnknown_FinishesTheDispatchAndKeepsTheWholeHistory()
    {
        // Arrange
        dispatch.RecordSentInstruction(instructionId, Company, 50, SentAt);
        dispatch.RecordAnswer(instructionId, CompanyAnswer.UnknownForNow("No answer within 5 seconds"), AnsweredAt);
        dispatch.RecordAnswer(instructionId, CompanyAnswer.UnknownForNow("HTTP status 503"), AnsweredAt);

        // Act
        dispatch.RecordAnswer(instructionId, CompanyAnswer.Accept(50), AnsweredAt);

        // Assert
        Assert.Equal(DispatchStatus.Completed, dispatch.Status);
        Assert.Equal(50, dispatch.ConfirmedMw);
        Assert.Equal(
            [InstructionStatus.Sent, InstructionStatus.Unknown, InstructionStatus.Accepted],
            dispatch.Instructions[0].History.Select(change => change.NewStatus));
    }

    [Fact]
    public void RecordAnswer_SameAnswerAgain_ChangesNothing()
    {
        // Arrange
        dispatch.RecordSentInstruction(instructionId, Company, 50, SentAt);
        dispatch.RecordAnswer(instructionId, CompanyAnswer.Accept(30), AnsweredAt);

        // Act
        bool isRecorded = dispatch.RecordAnswer(instructionId, CompanyAnswer.Accept(30), AnsweredAt);

        // Assert
        Assert.False(isRecorded);
        Assert.Equal(2, dispatch.Instructions[0].History.Count);
        Assert.Equal(3, dispatch.History.Count);
    }

    [Fact]
    public void RecordAnswer_OtherAnswerAfterAFinalOne_IsRefused()
    {
        // Arrange
        dispatch.RecordSentInstruction(instructionId, Company, 50, SentAt);
        dispatch.RecordAnswer(instructionId, CompanyAnswer.Accept(50), AnsweredAt);

        // Act
        Exception? exception =
            Record.Exception(() => dispatch.RecordAnswer(instructionId, CompanyAnswer.Reject(), AnsweredAt));

        // Assert
        Assert.IsType<InvalidOperationException>(exception);
        Assert.Equal(50, dispatch.ConfirmedMw);
    }
}
