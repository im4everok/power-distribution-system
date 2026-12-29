using Dispatch.Api.Configuration;
using Microsoft.Extensions.Configuration;

namespace Dispatch.UnitTests.Configuration;

public class ApiSettingsTests
{
    [Theory]
    [InlineData("DURABLE_TASK_SCHEDULER_CONNECTION_STRING")]
    [InlineData("SqlConnectionString")]
    [InlineData("TASKHUB_NAME")]
    public void Read_OneSettingMissing_NamesThatSetting(string missingSetting)
    {
        // Arrange
        Dictionary<string, string?> values = CompleteSettings();
        values.Remove(missingSetting);

        // Act
        Exception? exception = Record.Exception(() => ApiSettings.Read(ConfigurationWith(values)));

        // Assert
        InvalidOperationException error = Assert.IsType<InvalidOperationException>(exception);
        Assert.StartsWith($"Missing required setting(s): {missingSetting}.", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Read_AllSettingsPresent_PutsTheTaskHubInTheAddressOfTheWorkflowEngine()
    {
        // Act
        ApiSettings settings = ApiSettings.Read(ConfigurationWith(CompleteSettings()));

        // Assert
        Assert.Equal("Server=example", settings.SqlConnectionString);
        Assert.Equal(
            "Endpoint=http://localhost:8080;Authentication=None;TaskHub=hub", settings.WorkflowEngineConnectionString);
    }

    private static Dictionary<string, string?> CompleteSettings() => new()
    {
        ["DURABLE_TASK_SCHEDULER_CONNECTION_STRING"] = "Endpoint=http://localhost:8080;Authentication=None",
        ["SqlConnectionString"] = "Server=example",
        ["TASKHUB_NAME"] = "hub",
    };

    private static IConfiguration ConfigurationWith(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();
}
