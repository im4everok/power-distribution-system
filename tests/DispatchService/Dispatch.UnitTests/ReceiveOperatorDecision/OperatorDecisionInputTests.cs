using System.Globalization;
using Dispatch.Application.ReceiveOperatorDecision;
using Dispatch.Domain.Dispatches;

namespace Dispatch.UnitTests.ReceiveOperatorDecision;

public class OperatorDecisionInputTests
{
    private const decimal AskedMw = 50;

    private static readonly OperatorDecisionInput Accepted = new("Accepted", 30, "Kim", "Confirmed by phone");
    private static readonly OperatorDecisionInput Rejected = new("Rejected", null, "Kim", "They did nothing");

    [Fact]
    public void ToDecision_Accepted_HasTheAmountNameAndReason()
    {
        // Act
        Dictionary<string, string[]> errors = Accepted.Validate(AskedMw);
        OperatorDecision decision = Accepted.ToDecision();

        // Assert
        Assert.Empty(errors);
        Assert.Equal(new OperatorDecision(InstructionStatus.Accepted, 30, "Kim", "Confirmed by phone"), decision);
    }

    [Fact]
    public void ToDecision_Rejected_ConfirmsNothing()
    {
        // Act
        Dictionary<string, string[]> errors = Rejected.Validate(AskedMw);
        OperatorDecision decision = Rejected.ToDecision();

        // Assert
        Assert.Empty(errors);
        Assert.Equal(new OperatorDecision(InstructionStatus.Rejected, 0, "Kim", "They did nothing"), decision);
    }

    [Fact]
    public void Validate_EmptyInput_NamesEveryRequiredField()
    {
        // Act
        Dictionary<string, string[]> errors = OperatorDecisionInput.Empty.Validate(AskedMw);

        // Assert
        Assert.Equal(["decidedBy", "outcome", "reason"], errors.Keys.Order());
    }

    [Theory]
    [InlineData("Unknown")]
    [InlineData("Sent")]
    [InlineData("1")]
    public void Validate_OtherOutcome_IsAnError(string outcome)
    {
        // Act
        Dictionary<string, string[]> errors = (Rejected with { Outcome = outcome }).Validate(AskedMw);

        // Assert
        Assert.Equal(["outcome"], errors.Keys);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("0.0001")]
    [InlineData("50.001")]
    public void Validate_AcceptedWithUnusableAmount_IsAnError(string? amount)
    {
        // Arrange
        decimal? confirmedMw = amount is null ? null : decimal.Parse(amount, CultureInfo.InvariantCulture);

        // Act
        Dictionary<string, string[]> errors = (Accepted with { ConfirmedMw = confirmedMw }).Validate(AskedMw);

        // Assert
        Assert.Equal(["confirmedMw"], errors.Keys);
    }

    [Fact]
    public void Validate_WholeAmountAccepted_FindsNoErrors()
    {
        // Act
        Dictionary<string, string[]> errors = (Accepted with { ConfirmedMw = AskedMw }).Validate(AskedMw);

        // Assert
        Assert.Empty(errors);
    }

    [Fact]
    public void Validate_RejectedWithAnAmount_IsAnError()
    {
        // Act
        Dictionary<string, string[]> errors = (Rejected with { ConfirmedMw = 30 }).Validate(AskedMw);

        // Assert
        Assert.Equal(["confirmedMw"], errors.Keys);
    }

    [Theory]
    [InlineData(80, 500, new string[0])]
    [InlineData(81, 500, new[] { "decidedBy" })]
    [InlineData(80, 501, new[] { "reason" })]
    public void Validate_LongNameOrReason_IsAnErrorAboveTheLimit(int nameLength, int reasonLength, string[] expectedErrors)
    {
        // Arrange
        OperatorDecisionInput input = Accepted with
        {
            DecidedBy = new string('a', nameLength),
            Reason = new string('b', reasonLength),
        };

        // Act
        Dictionary<string, string[]> errors = input.Validate(AskedMw);

        // Assert
        Assert.Equal(expectedErrors, errors.Keys);
    }

    [Fact]
    public void Validate_BlankNameAndReason_AreErrors()
    {
        // Act
        Dictionary<string, string[]> errors = (Accepted with { DecidedBy = " ", Reason = "\t" }).Validate(AskedMw);

        // Assert
        Assert.Equal(["decidedBy", "reason"], errors.Keys.Order());
    }
}
