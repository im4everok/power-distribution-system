using Dispatch.Functions.Errors;
using Dispatch.UnitTests.Fakes;

namespace Dispatch.UnitTests.Errors;

public class FunctionContextExtensionsTests
{
    [Theory]
    [InlineData(1, true)]
    [InlineData(null, false)]
    public void IsMessage_WithOrWithoutADeliveryCount_TellsWhatStartedTheFunction(int? deliveryCount, bool expected)
    {
        // Arrange
        var context = new FakeFunctionContext(deliveryCount);

        // Act
        bool isMessage = context.IsMessage;

        // Assert
        Assert.Equal(expected, isMessage);
    }
}
