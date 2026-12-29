using System.Net;
using Dispatch.IntegrationTests.Hosting;

namespace Dispatch.IntegrationTests;

public class UnreachableDatabaseTests
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task HealthCheck_DatabaseUnreachable_Returns503WithoutDetails()
    {
        // Arrange
        await using ApiApp api = await ApiApp.StartWithoutDatabase(CancellationToken);

        // Act
        using HttpResponseMessage response = await api.Client.GetAsync("/api/health", CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("""{"database":"unreachable"}""", await response.Content.ReadAsStringAsync(CancellationToken));
        Assert.Contains("The database doesn't answer", api.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("Password=wrong", api.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetDispatch_UnexpectedError_IsLoggedInFullButReturnsNoDetails()
    {
        // Arrange
        string eventId = Guid.NewGuid().ToString();
        await using ApiApp api = await ApiApp.StartWithoutDatabase(CancellationToken);

        // Act
        using HttpResponseMessage response = await api.Client.GetAsync($"/api/dispatches/{eventId}", CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        string body = await response.Content.ReadAsStringAsync(CancellationToken);
        Assert.Contains("Something went wrong", body, StringComparison.Ordinal);
        Assert.DoesNotContain("Sql", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("   at ", body, StringComparison.Ordinal);
        await api.WaitForOutput($"Unexpected error in GetDispatch for event {eventId}", CancellationToken);
        await api.WaitForOutput("Microsoft.Data.SqlClient.SqlException", CancellationToken);
    }
}
