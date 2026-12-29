using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Dispatch.Functions.Database;

/// <summary>Checks whether the database answers.</summary>
public sealed class DatabaseConnectionCheck(DispatchDbContext database, ILogger<DatabaseConnectionCheck> logger)
{
    private const int CommandTimeoutInSeconds = 5;

    /// <summary>Runs a query that needs no tables. A failure is logged, and gives <see langword="false"/>.</summary>
    public async Task<bool> CanConnect(CancellationToken cancellationToken)
    {
        try
        {
            database.Database.SetCommandTimeout(CommandTimeoutInSeconds);
            await database.Database.ExecuteSqlAsync($"SELECT 1", cancellationToken);
            return true;
        }
        catch (SqlException exception)
        {
            logger.LogError(exception, "The database doesn't answer");
            return false;
        }
    }
}
