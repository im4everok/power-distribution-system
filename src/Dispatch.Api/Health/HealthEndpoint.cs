using Dispatch.Infrastructure.Database;

namespace Dispatch.Api.Health;

/// <summary>Tells whether the API can do its work.</summary>
internal static class HealthEndpoint
{
    extension(IEndpointRouteBuilder routes)
    {
        /// <summary>Adds the endpoint.</summary>
        public void MapHealthEndpoint() => routes.MapGet("/api/health", Check).WithName("Health");
    }

    /// <summary>Answers 200 when the database can be reached, and 503 when it can't.</summary>
    private static async Task<IResult> Check(DatabaseConnectionCheck databaseConnection, CancellationToken cancellationToken)
    {
        bool canConnect = await databaseConnection.CanConnect(cancellationToken);

        return canConnect
            ? Results.Ok(new { database = "ok" })
            : Results.Json(new { database = "unreachable" }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
}
