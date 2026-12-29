using System.Net;
using Dispatch.IntegrationTests.Hosting;

namespace Dispatch.IntegrationTests;

public class HealthEndpointTests(RunningService service)
{
    [Fact]
    public async Task Check_DatabaseRuns_Returns200()
    {
        // Act
        using HttpResponseMessage response =
            await service.Client.GetAsync("/api/health", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
