using System.Globalization;
using Dispatch.Domain.Dispatches;

namespace Dispatch.UnitTests.Domain;

public class ConfirmedAmountTests
{
    private const decimal AskedMw = 50;

    private static readonly DateTimeOffset Now = new(2026, 1, 15, 12, 0, 0, TimeSpan.Zero);

    private readonly Guid instructionId = Guid.NewGuid();
    private readonly ReductionDispatch dispatch =
        ReductionDispatch.Create(new ReductionRequest("evt-1", AskedMw, Now.AddHours(5), Now.AddHours(7), Now));

    [Theory]
    [InlineData("0.001", true)]
    [InlineData("50", true)]
    [InlineData("50.001", false)]
    [InlineData("0", false)]
    [InlineData("-1", false)]
    [InlineData("0.0001", false)]
    public void CanConfirm_Amount_IsPossibleUpToWhatWasAsked(string amount, bool expected)
    {
        // Act
        bool isPossible = CompanyInstruction.CanConfirm(decimal.Parse(amount, CultureInfo.InvariantCulture), AskedMw);

        // Assert
        Assert.Equal(expected, isPossible);
    }

    [Theory]
    [InlineData(51)]
    [InlineData(0)]
    public void RecordAnswer_AcceptedImpossibleAmount_IsRefusedAndChangesNothing(int confirmedMw)
    {
        // Arrange
        dispatch.RecordSentInstruction(instructionId, "company-a", AskedMw, Now);

        // Act
        void Act() => dispatch.RecordAnswer(instructionId, CompanyAnswer.Accept(confirmedMw), Now);

        // Assert
        Assert.Throws<InvalidOperationException>(Act);
        AssertNothingConfirmed(InstructionStatus.Sent);
    }

    [Fact]
    public void RecordAnswer_RejectedWithAnAmount_IsRefusedAndChangesNothing()
    {
        // Arrange
        dispatch.RecordSentInstruction(instructionId, "company-a", AskedMw, Now);

        // Act
        void Act() =>
            dispatch.RecordAnswer(instructionId, new CompanyAnswer(InstructionStatus.Rejected, 10, "Refused"), Now);

        // Assert
        Assert.Throws<InvalidOperationException>(Act);
        AssertNothingConfirmed(InstructionStatus.Sent);
    }

    [Fact]
    public void RecordOperatorDecision_AcceptedMoreThanAsked_IsRefusedAndChangesNothing()
    {
        // Arrange
        dispatch.RecordSentInstruction(instructionId, "company-a", AskedMw, Now);
        dispatch.RecordAnswer(instructionId, CompanyAnswer.Unknown("No answer"), Now);

        // Act
        void Act() => dispatch.RecordOperatorDecision(instructionId, OperatorDecision.Accept(51, "Kim", "By phone"), Now);

        // Assert
        Assert.Throws<InvalidOperationException>(Act);
        AssertNothingConfirmed(InstructionStatus.Unknown);
    }

    private void AssertNothingConfirmed(InstructionStatus expectedStatus)
    {
        CompanyInstruction instruction = Assert.Single(dispatch.Instructions);
        Assert.Equal(expectedStatus, instruction.Status);
        Assert.Equal(0, dispatch.ConfirmedMw);
        Assert.Equal(DispatchStatus.InProgress, dispatch.Status);
    }
}
