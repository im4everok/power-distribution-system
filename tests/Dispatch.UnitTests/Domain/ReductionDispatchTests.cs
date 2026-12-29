using Dispatch.Domain.Dispatches;

namespace Dispatch.UnitTests.Domain;

public class ReductionDispatchTests
{
    private const string Company = "company-a";

    private static readonly DateTimeOffset ReceivedAt = new(2026, 1, 15, 16, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset SentAt = ReceivedAt.AddSeconds(1);
    private static readonly DateTimeOffset AnsweredAt = ReceivedAt.AddSeconds(2);

    private readonly Guid instructionId = Guid.NewGuid();
    private readonly ReductionDispatch dispatch = ReductionDispatch.Create(
        new ReductionRequest("evt-1", 50, ReceivedAt.AddHours(1), ReceivedAt.AddHours(3), ReceivedAt));

    [Fact]
    public void Create_NewRequest_IsRequestedWithOneHistoryEntry()
    {
        // Assert
        Assert.Equal(DispatchStatus.Requested, dispatch.Status);
        AssertChange(
            Assert.Single(dispatch.History), null, DispatchStatus.Requested, ReceivedAt, "Grid operator", "Request received");
    }

    [Fact]
    public void RecordAnswer_LastOpenInstruction_KeepsEveryStatusWithWhenWhoAndWhy()
    {
        // Act
        dispatch.RecordSentInstruction(instructionId, Company, 50, SentAt);
        dispatch.RecordAnswer(instructionId, CompanyAnswer.Accept(30), AnsweredAt);

        // Assert
        Assert.Equal(3, dispatch.History.Count);
        AssertChange(
            dispatch.History[1],
            DispatchStatus.Requested,
            DispatchStatus.InProgress,
            SentAt,
            "System",
            "Started contacting companies");
        AssertChange(
            dispatch.History[2],
            DispatchStatus.InProgress,
            DispatchStatus.PartiallyCompleted,
            AnsweredAt,
            "System",
            "Confirmed 30 of 50 MW");
    }

    [Fact]
    public void RecordSentInstruction_DispatchHasEnded_IsRefusedAndChangesNothing()
    {
        // Arrange
        dispatch.RecordSentInstruction(instructionId, Company, 50, SentAt);
        dispatch.RecordAnswer(instructionId, CompanyAnswer.Reject(), AnsweredAt);

        // Act
        void Act() => dispatch.RecordSentInstruction(Guid.NewGuid(), Company, 50, AnsweredAt);

        // Assert
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(Act);
        Assert.Contains("from Failed to InProgress", exception.Message, StringComparison.Ordinal);
        Assert.Equal(DispatchStatus.Failed, dispatch.Status);
        Assert.Equal(3, dispatch.History.Count);
        Assert.Single(dispatch.Instructions);
    }

    private static void AssertChange(
        StatusChange<DispatchStatus> change,
        DispatchStatus? oldStatus,
        DispatchStatus newStatus,
        DateTimeOffset changedAt,
        string changedBy,
        string reason)
    {
        Assert.Equal(oldStatus, change.OldStatus);
        Assert.Equal(newStatus, change.NewStatus);
        Assert.Equal(changedAt, change.ChangedAtUtc);
        Assert.Equal(changedBy, change.ChangedBy);
        Assert.Equal(reason, change.Reason);
    }
}
