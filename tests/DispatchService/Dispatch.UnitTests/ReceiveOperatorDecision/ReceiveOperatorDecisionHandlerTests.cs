using Dispatch.Application.ReceiveOperatorDecision;
using Dispatch.Domain.Dispatches;
using Dispatch.UnitTests.Fakes;

namespace Dispatch.UnitTests.ReceiveOperatorDecision;

public class ReceiveOperatorDecisionHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 15, 12, 0, 0, TimeSpan.Zero);
    private static readonly OperatorDecisionInput Accepted = new("Accepted", 30, "Kim", "Confirmed by phone");

    private readonly Guid instructionId = Guid.NewGuid();
    private readonly FakeWorkflowEngine workflows = new();

    [Fact]
    public async Task Handle_UnknownInstruction_SendsTheDecisionToTheWorkflowAndSavesNothingItself()
    {
        // Arrange
        FakeDispatchStore store = CreateStore(CompanyAnswer.Unknown("No answer"));

        // Act
        ReceiveOperatorDecisionResult result = await Handle(store, workflows, instructionId, Accepted);

        // Assert
        Assert.Equal(new ReceiveOperatorDecisionResult.Received("evt-1", instructionId), result);
        Assert.Equal(
            ("evt-1", instructionId, OperatorDecision.Accept(30, "Kim", "Confirmed by phone")),
            Assert.Single(workflows.Decisions));
        Assert.Equal(0, store.SavedChanges);
        Assert.Equal(InstructionStatus.Unknown, store.Saved!.Instructions[0].Status);
    }

    [Fact]
    public async Task Handle_CompanyAlreadyAnswered_SendsNothing()
    {
        // Act
        ReceiveOperatorDecisionResult result =
            await Handle(CreateStore(CompanyAnswer.Accept(50)), workflows, instructionId, Accepted);

        // Assert
        Assert.Equal(new ReceiveOperatorDecisionResult.NotUnknown(InstructionStatus.Accepted), result);
        Assert.Empty(workflows.Decisions);
    }

    [Fact]
    public async Task Handle_MoreMwThanAsked_NamesTheErrorAndSendsNothing()
    {
        // Act
        ReceiveOperatorDecisionResult result = await Handle(
            CreateStore(CompanyAnswer.Unknown("No answer")), workflows, instructionId, Accepted with { ConfirmedMw = 51 });

        // Assert
        Assert.Equal(["confirmedMw"], Assert.IsType<ReceiveOperatorDecisionResult.Invalid>(result).Errors.Keys);
        Assert.Empty(workflows.Decisions);
    }

    [Fact]
    public async Task Handle_InstructionOfNoDispatch_IsNotFound()
    {
        // Act
        ReceiveOperatorDecisionResult result = await Handle(
            CreateStore(CompanyAnswer.Unknown("No answer")), workflows, Guid.NewGuid(), Accepted);

        // Assert
        Assert.IsType<ReceiveOperatorDecisionResult.InstructionNotFound>(result);
    }

    [Fact]
    public async Task Handle_WorkflowHasStopped_SaysThatTheDecisionHadNoEffect()
    {
        // Act
        ReceiveOperatorDecisionResult result = await Handle(
            CreateStore(CompanyAnswer.Unknown("No answer")),
            new FakeWorkflowEngine { HasStopped = true },
            instructionId,
            Accepted);

        // Assert
        Assert.IsType<ReceiveOperatorDecisionResult.WorkflowStopped>(result);
    }

    private FakeDispatchStore CreateStore(CompanyAnswer answer)
    {
        ReductionDispatch dispatch =
            ReductionDispatch.Create(new ReductionRequest("evt-1", 50, Now.AddHours(5), Now.AddHours(7), Now));
        dispatch.RecordSentInstruction(instructionId, "company-a", 50, Now);
        dispatch.RecordAnswer(instructionId, answer, Now);
        return new FakeDispatchStore(dispatch);
    }

    private static Task<ReceiveOperatorDecisionResult> Handle(
        FakeDispatchStore store, FakeWorkflowEngine workflows, Guid instructionId, OperatorDecisionInput input) =>
        new ReceiveOperatorDecisionHandler(store, workflows)
            .Handle("evt-1", instructionId, input, TestContext.Current.CancellationToken);
}
