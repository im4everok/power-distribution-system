using Dispatch.Application.SendInstruction;
using Dispatch.Domain.Dispatches;
using Dispatch.UnitTests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;

namespace Dispatch.UnitTests.SendInstruction;

public class RecordAnswerHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 15, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Handle_SameAnswerTwice_SavesItOnce()
    {
        // Arrange
        var received = new ReceivedAnswer("evt-1", Guid.NewGuid(), CompanyAnswer.Accept(50));
        ReductionDispatch dispatch =
            ReductionDispatch.Create(new ReductionRequest("evt-1", 50, Now.AddHours(5), Now.AddHours(7), Now));
        dispatch.RecordSentInstruction(received.InstructionId, "company-a", 50, Now);
        var store = new FakeDispatchStore(dispatch);
        var handler = new RecordAnswerHandler(store, TimeProvider.System, NullLogger<RecordAnswerHandler>.Instance);

        // Act
        await handler.Handle(received, TestContext.Current.CancellationToken);
        await handler.Handle(received, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(1, store.SavedChanges);
        Assert.Equal(DispatchStatus.Completed, dispatch.Status);
    }
}
