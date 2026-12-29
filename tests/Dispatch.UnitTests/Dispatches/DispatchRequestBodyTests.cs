using System.Globalization;
using Dispatch.Functions.Dispatches;

namespace Dispatch.UnitTests.Dispatches;

public class DispatchRequestBodyTests
{
    private static readonly DateTime Start = new(2026, 1, 15, 17, 0, 0, DateTimeKind.Utc);
    private static readonly DispatchRequestBody ValidBody = new("evt-1", 50, Start, Start.AddHours(2));

    [Fact]
    public void Validate_ValidBody_FindsNoErrors()
    {
        // Act
        Dictionary<string, string[]> errors = ValidBody.Validate();

        // Assert
        Assert.Empty(errors);
    }

    [Fact]
    public void Validate_EmptyBody_NamesEveryField()
    {
        // Act
        Dictionary<string, string[]> errors = new DispatchRequestBody(null, null, null, null).Validate();

        // Assert
        Assert.Equal(["amountMw", "endTimeUtc", "eventId", "startTimeUtc"], errors.Keys.Order());
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("a/b")]
    [InlineData("a b")]
    [InlineData("a?b")]
    [InlineData("evt-1\n")]
    public void Validate_UnusableEventId_IsAnError(string eventId)
    {
        // Act
        Dictionary<string, string[]> errors = (ValidBody with { EventId = eventId }).Validate();

        // Assert
        Assert.Equal(["eventId"], errors.Keys);
    }

    [Theory]
    [InlineData(100, 0)]
    [InlineData(101, 1)]
    public void Validate_LongEventId_IsAnErrorAboveTheLimit(int length, int expectedErrors)
    {
        // Act
        Dictionary<string, string[]> errors = (ValidBody with { EventId = new string('a', length) }).Validate();

        // Assert
        Assert.Equal(expectedErrors, errors.Count);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("0.0001")]
    [InlineData("100000.001")]
    public void Validate_UnusableAmount_IsAnError(string amount)
    {
        // Arrange
        decimal amountMw = decimal.Parse(amount, CultureInfo.InvariantCulture);

        // Act
        Dictionary<string, string[]> errors = (ValidBody with { AmountMw = amountMw }).Validate();

        // Assert
        Assert.Equal(["amountMw"], errors.Keys);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Validate_EndNotAfterStart_IsAnError(int hoursAfterStart)
    {
        // Act
        Dictionary<string, string[]> errors = (ValidBody with { EndTimeUtc = Start.AddHours(hoursAfterStart) }).Validate();

        // Assert
        Assert.Equal(["endTimeUtc"], errors.Keys);
    }

    [Fact]
    public void Validate_TimeWithoutUtcMark_IsAnError()
    {
        // Arrange
        DateTime withoutMark = DateTime.SpecifyKind(Start, DateTimeKind.Unspecified);

        // Act
        Dictionary<string, string[]> errors = (ValidBody with { StartTimeUtc = withoutMark }).Validate();

        // Assert
        Assert.Equal(["startTimeUtc"], errors.Keys);
    }
}
