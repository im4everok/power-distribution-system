using Dispatch.Functions.Configuration;
using Microsoft.Extensions.Configuration;

namespace Dispatch.UnitTests.Configuration;

public class DispatchSettingsTests
{
    [Theory]
    [InlineData("AzureWebJobsStorage")]
    [InlineData("CompanyApiUrl")]
    [InlineData("DURABLE_TASK_SCHEDULER_CONNECTION_STRING")]
    [InlineData("SqlConnectionString")]
    [InlineData("TASKHUB_NAME")]
    public void Read_OneSettingMissing_NamesThatSetting(string missingSetting)
    {
        // Arrange
        Dictionary<string, string?> values = CompleteSettings();
        values.Remove(missingSetting);

        // Act
        Exception? exception = Record.Exception(() => DispatchSettings.Read(ConfigurationWith(values)));

        // Assert
        InvalidOperationException error = Assert.IsType<InvalidOperationException>(exception);
        Assert.StartsWith($"Missing required setting(s): {missingSetting}.", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Read_SettingIsBlank_CountsAsMissing()
    {
        // Arrange
        Dictionary<string, string?> values = CompleteSettings();
        values["SqlConnectionString"] = " ";

        // Act
        Exception? exception = Record.Exception(() => DispatchSettings.Read(ConfigurationWith(values)));

        // Assert
        InvalidOperationException error = Assert.IsType<InvalidOperationException>(exception);
        Assert.Contains("SqlConnectionString", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Read_SeveralSettingsMissing_NamesAllOfThem()
    {
        // Arrange
        Dictionary<string, string?> values = CompleteSettings();
        values.Remove("SqlConnectionString");
        values.Remove("TASKHUB_NAME");

        // Act
        Exception? exception = Record.Exception(() => DispatchSettings.Read(ConfigurationWith(values)));

        // Assert
        InvalidOperationException error = Assert.IsType<InvalidOperationException>(exception);
        Assert.Contains("SqlConnectionString", error.Message, StringComparison.Ordinal);
        Assert.Contains("TASKHUB_NAME", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Read_SettingMissing_DoesNotShowOtherValues()
    {
        // Arrange
        Dictionary<string, string?> values = CompleteSettings();
        values.Remove("TASKHUB_NAME");
        values["SqlConnectionString"] = "Password=not-a-real-password";

        // Act
        Exception? exception = Record.Exception(() => DispatchSettings.Read(ConfigurationWith(values)));

        // Assert
        Assert.NotNull(exception);
        Assert.DoesNotContain("not-a-real-password", exception.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Read_AllSettingsPresent_ReturnsTheConnectionString()
    {
        // Arrange
        Dictionary<string, string?> values = CompleteSettings();
        values["SqlConnectionString"] = "Server=example";

        // Act
        DispatchSettings settings = DispatchSettings.Read(ConfigurationWith(values));

        // Assert
        Assert.Equal("Server=example", settings.SqlConnectionString);
    }

    [Theory]
    [InlineData("localhost:7080")]
    [InlineData("/instructions")]
    public void Read_CompanyApiUrlIsNoFullAddress_NamesThatSetting(string unusableUrl)
    {
        // Arrange
        Dictionary<string, string?> values = CompleteSettings();
        values["CompanyApiUrl"] = unusableUrl;

        // Act
        Exception? exception = Record.Exception(() => DispatchSettings.Read(ConfigurationWith(values)));

        // Assert
        InvalidOperationException error = Assert.IsType<InvalidOperationException>(exception);
        Assert.Contains("CompanyApiUrl", error.Message, StringComparison.Ordinal);
    }

    private static Dictionary<string, string?> CompleteSettings() => new()
    {
        ["AzureWebJobsStorage"] = "storage",
        ["CompanyApiUrl"] = "http://company.example",
        ["DURABLE_TASK_SCHEDULER_CONNECTION_STRING"] = "scheduler",
        ["SqlConnectionString"] = "database",
        ["TASKHUB_NAME"] = "hub",
    };

    private static IConfiguration ConfigurationWith(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();
}
