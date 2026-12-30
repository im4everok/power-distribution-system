using Dispatch.IntegrationTests.Hosting;

namespace Dispatch.IntegrationTests;

public class MissingSettingTests
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("AzureWebJobsStorage")]
    [InlineData("ChangeLoadQueueName")]
    [InlineData("ServiceBusConnectionString")]
    [InlineData("SqlConnectionString")]
    [InlineData("TASKHUB_NAME")]
    public async Task StartWorkflows_RequiredSettingMissing_StopsAndNamesTheSetting(string missingSetting)
    {
        // Arrange
        var settings = new Dictionary<string, string> { [missingSetting] = " " };

        // Act
        await using FunctionsApp app = await FunctionsApp.Launch(settings, CancellationToken);
        await app.WaitForExit(CancellationToken);

        // Assert
        Assert.Contains($"Missing required setting(s): {missingSetting}.", app.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task StartApi_RequiredSettingMissing_StopsAndNamesTheSetting()
    {
        // Arrange
        var settings = new Dictionary<string, string> { ["SqlConnectionString"] = " " };

        // Act
        await using ApiApp api = await ApiApp.Launch(settings, CancellationToken);
        await api.WaitForExit(CancellationToken);

        // Assert
        Assert.Contains("Missing required setting(s): SqlConnectionString.", api.Output, StringComparison.Ordinal);
    }
}
