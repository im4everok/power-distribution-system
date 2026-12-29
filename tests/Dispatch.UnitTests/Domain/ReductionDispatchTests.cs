using Dispatch.Domain.Dispatches;

namespace Dispatch.UnitTests.Domain;

public class ReductionDispatchTests
{
    private static readonly DateTimeOffset ReceivedAt = new(2026, 1, 15, 16, 0, 0, TimeSpan.Zero);
    private static readonly ChangeDetails Details = new(ReceivedAt.AddMinutes(1), "Test", "Because of the test");

    [Fact]
    public void Create_NewRequest_IsRequestedWithOneHistoryEntry()
    {
        // Act
        ReductionDispatch dispatch = CreateDispatch();

        // Assert
        Assert.Equal(DispatchStatus.Requested, dispatch.Status);
        StatusChange<DispatchStatus> entry = Assert.Single(dispatch.History);
        Assert.Null(entry.OldStatus);
        Assert.Equal(DispatchStatus.Requested, entry.NewStatus);
        Assert.Equal(ReceivedAt, entry.ChangedAtUtc);
        Assert.Equal("Grid operator", entry.ChangedBy);
        Assert.Equal("Request received", entry.Reason);
    }

    [Theory]
    [InlineData(DispatchStatus.InProgress)]
    [InlineData(DispatchStatus.Failed)]
    [InlineData(DispatchStatus.Cancelled)]
    [InlineData(DispatchStatus.InProgress, DispatchStatus.Completed)]
    [InlineData(DispatchStatus.InProgress, DispatchStatus.PartiallyCompleted)]
    [InlineData(DispatchStatus.InProgress, DispatchStatus.Failed)]
    [InlineData(DispatchStatus.InProgress, DispatchStatus.Cancelled)]
    public void ChangeStatus_AllowedChanges_EndsWithTheLastStatus(params DispatchStatus[] changes)
    {
        // Arrange
        ReductionDispatch dispatch = CreateDispatch();

        // Act
        ChangeStatuses(dispatch, changes);

        // Assert
        Assert.Equal(changes[^1], dispatch.Status);
        Assert.Equal([DispatchStatus.Requested, .. changes], dispatch.History.Select(entry => entry.NewStatus));
    }

    [Fact]
    public void ChangeStatus_AllowedChange_RecordsOldStatusWhenWhoAndWhy()
    {
        // Arrange
        ReductionDispatch dispatch = CreateDispatch();

        // Act
        dispatch.ChangeStatus(DispatchStatus.InProgress, Details);

        // Assert
        StatusChange<DispatchStatus> entry = dispatch.History[^1];
        Assert.Equal(DispatchStatus.Requested, entry.OldStatus);
        Assert.Equal(DispatchStatus.InProgress, entry.NewStatus);
        Assert.Equal(ReceivedAt.AddMinutes(1), entry.ChangedAtUtc);
        Assert.Equal("Test", entry.ChangedBy);
        Assert.Equal("Because of the test", entry.Reason);
    }

    [Theory]
    [InlineData(DispatchStatus.Requested)]
    [InlineData(DispatchStatus.Completed)]
    [InlineData(DispatchStatus.InProgress, DispatchStatus.InProgress)]
    [InlineData(DispatchStatus.InProgress, DispatchStatus.Requested)]
    [InlineData(DispatchStatus.InProgress, DispatchStatus.Completed, DispatchStatus.Cancelled)]
    [InlineData(DispatchStatus.InProgress, DispatchStatus.PartiallyCompleted, DispatchStatus.InProgress)]
    [InlineData(DispatchStatus.Failed, DispatchStatus.InProgress)]
    [InlineData(DispatchStatus.Cancelled, DispatchStatus.InProgress)]
    public void ChangeStatus_LastChangeNotAllowed_IsRefusedAndChangesNothing(params DispatchStatus[] changes)
    {
        // Arrange
        ReductionDispatch dispatch = CreateDispatch();
        ChangeStatuses(dispatch, changes[..^1]);
        DispatchStatus statusBefore = dispatch.Status;

        // Act
        void Act() => dispatch.ChangeStatus(changes[^1], Details);

        // Assert
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(Act);
        Assert.Contains($"from {statusBefore} to {changes[^1]}", exception.Message, StringComparison.Ordinal);
        Assert.Equal(statusBefore, dispatch.Status);
        Assert.Equal(changes.Length, dispatch.History.Count);
    }

    private static ReductionDispatch CreateDispatch() =>
        ReductionDispatch.Create(new ReductionRequest("evt-1", 50, ReceivedAt.AddHours(1), ReceivedAt.AddHours(3), ReceivedAt));

    private static void ChangeStatuses(ReductionDispatch dispatch, DispatchStatus[] changes)
    {
        foreach (DispatchStatus status in changes)
        {
            dispatch.ChangeStatus(status, Details);
        }
    }
}
