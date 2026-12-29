using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Dispatch.Infrastructure.Database;

/// <summary>Checks whether the database answers.</summary>
public sealed class DatabaseConnectionCheck
{
    private readonly DispatchDbContext database;
    private readonly ILogger<DatabaseConnectionCheck> logger;

    internal DatabaseConnectionCheck(DispatchDbContext database, ILogger<DatabaseConnectionCheck> logger)
    {
        this.database = database;
        this.logger = logger;
    }

    /// <summary>Runs a query that needs no tables. A failure is logged, and gives <see langword="false"/>.</summary>
    public async Task<bool> CanConnect(CancellationToken cancellationToken)
    {
        try
        {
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
