using System.Net;
using Dispatch.IntegrationTests.Hosting;

namespace Dispatch.IntegrationTests;

public class UnreachableDatabaseTests
{
    [Fact]
    public async Task HealthCheck_DatabaseUnreachable_Returns503WithoutDetails()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        const string nothingListensHere = "Server=127.0.0.1,1;Database=Dispatch;User ID=sa;Password=wrong;Connect Timeout=3";
        var settings = new Dictionary<string, string>
        {
            ["TASKHUB_NAME"] = "tests-no-database",
            ["SqlConnectionString"] = nothingListensHere,
        };
        await using FunctionsApp app = await FunctionsApp.Start(settings, cancellationToken);

        // Act
        using HttpResponseMessage response = await app.Client.GetAsync("/api/health", cancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(
            """{"database":"unreachable"}""", await response.Content.ReadAsStringAsync(cancellationToken));
        Assert.Contains("The database doesn't answer", app.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("Password=wrong", app.Output, StringComparison.Ordinal);
    }
}
