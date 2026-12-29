using Dispatch.Functions.Database;
using Microsoft.AspNetCore.Http;
using Microsoft.Azure.Functions.Worker;

namespace Dispatch.Functions.Health;

/// <summary>Tells whether the app can do its work.</summary>
public sealed class HealthEndpoint(DatabaseConnectionCheck databaseConnection)
{
    /// <summary>Answers 200 when the database can be reached, and 503 when it can't.</summary>
    [Function("Health")]
    public async Task<IResult> Check(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "health")] HttpRequest request,
        CancellationToken cancellationToken)
    {
        bool canConnect = await databaseConnection.CanConnect(cancellationToken);

        return canConnect
            ? Results.Ok(new { database = "ok" })
            : Results.Json(new { database = "unreachable" }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
}
