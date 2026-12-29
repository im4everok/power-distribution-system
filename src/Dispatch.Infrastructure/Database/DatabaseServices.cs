using Dispatch.Application.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Dispatch.Infrastructure.Database;

/// <summary>Registers the dispatch database in the same way for every app that uses it.</summary>
public static class DatabaseServices
{
    private const int TimeoutInSeconds = 5;

    extension(IServiceCollection services)
    {
        /// <summary>Makes <see cref="IDispatchStore"/> and <see cref="DatabaseConnectionCheck"/> available.</summary>
        public void AddDispatchDatabase(string connectionString)
        {
            services.AddDbContext<DispatchDbContext>(options => options.UseSqlServer(
                connectionString, sqlServer => sqlServer.CommandTimeout(TimeoutInSeconds)));
            services.AddScoped<IDispatchStore, DispatchStore>();
            services.AddScoped(provider => new DatabaseConnectionCheck(
                provider.GetRequiredService<DispatchDbContext>(),
                provider.GetRequiredService<ILogger<DatabaseConnectionCheck>>()));
        }
    }
}
