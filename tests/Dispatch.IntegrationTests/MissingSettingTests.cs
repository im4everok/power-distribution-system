using Dispatch.IntegrationTests.Hosting;

namespace Dispatch.IntegrationTests;

public class MissingSettingTests
{
    [Theory]
    [InlineData("AzureWebJobsStorage")]
    [InlineData("SqlConnectionString")]
    [InlineData("TASKHUB_NAME")]
    public async Task Start_RequiredSettingMissing_StopsAndNamesTheSetting(string missingSetting)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        var settings = new Dictionary<string, string> { [missingSetting] = " " };

        // Act
        await using FunctionsApp app = await FunctionsApp.Launch(settings, cancellationToken);
        await app.WaitForExit(cancellationToken);

        // Assert
        Assert.Contains($"Missing required setting(s): {missingSetting}.", app.Output, StringComparison.Ordinal);
    }
}
