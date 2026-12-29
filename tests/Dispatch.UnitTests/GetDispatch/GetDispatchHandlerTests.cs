using Dispatch.Application.Abstractions;
using Dispatch.Application.GetDispatch;
using Dispatch.Domain.Dispatches;
using Dispatch.UnitTests.Fakes;

namespace Dispatch.UnitTests.GetDispatch;

public class GetDispatchHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 15, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Handle_SavedDispatch_ReturnsIt()
    {
        // Arrange
        ReductionDispatch dispatch =
            ReductionDispatch.Create(new ReductionRequest("evt-1", 50, Now.AddHours(5), Now.AddHours(7), Now));

        // Act
        GetDispatchResult result = await Handle("evt-1", new FakeDispatchStore(dispatch), WorkflowState.Started);

        // Assert
        Assert.Same(dispatch, Assert.IsType<GetDispatchResult.Found>(result).Dispatch);
    }

    [Theory]
    [MemberData(nameof(ResultsWithoutADispatch))]
    public async Task Handle_NothingSaved_TellsWhatTheWorkflowEngineKnows(WorkflowState state, GetDispatchResult expected)
    {
        // Act
        GetDispatchResult result = await Handle("evt-1", new FakeDispatchStore(), state);

        // Assert
        Assert.Equal(expected, result);
    }

    [Fact]
    public async Task Handle_EventIdThatCannotExist_IsNotFoundWithoutAskingTheEngine()
    {
        // Act
        GetDispatchResult result = await Handle("a b", new FakeDispatchStore(), WorkflowState.Started);

        // Assert
        Assert.IsType<GetDispatchResult.NotFound>(result);
    }

    public static TheoryData<WorkflowState, GetDispatchResult> ResultsWithoutADispatch() => new()
    {
        { WorkflowState.Started, new GetDispatchResult.NotSavedYet("evt-1") },
        { WorkflowState.Failed, new GetDispatchResult.NeverSaved("evt-1") },
        { WorkflowState.NotFound, new GetDispatchResult.NotFound() },
    };

    private static Task<GetDispatchResult> Handle(string eventId, FakeDispatchStore store, WorkflowState state) =>
        new GetDispatchHandler(store, new FakeWorkflowEngine { State = state })
            .Handle(eventId, TestContext.Current.CancellationToken);
}
