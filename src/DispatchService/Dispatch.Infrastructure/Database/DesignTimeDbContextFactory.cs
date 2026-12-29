using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Dispatch.Infrastructure.Database;

/// <summary>Lets the <c>dotnet ef</c> tool use the database without starting the app.</summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<DispatchDbContext>
{
    /// <summary>Uses the connection string from the environment. Without one, only commands that need no database work.</summary>
    public DispatchDbContext CreateDbContext(string[] args)
    {
        string? connectionString = Environment.GetEnvironmentVariable("SqlConnectionString");
        DbContextOptions<DispatchDbContext> options =
            new DbContextOptionsBuilder<DispatchDbContext>().UseSqlServer(connectionString).Options;

        return new DispatchDbContext(options);
    }
}
