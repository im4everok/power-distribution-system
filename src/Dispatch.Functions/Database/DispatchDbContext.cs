using Microsoft.EntityFrameworkCore;

namespace Dispatch.Functions.Database;

/// <summary>Gives access to the dispatch database.</summary>
public sealed class DispatchDbContext(DbContextOptions<DispatchDbContext> options) : DbContext(options);
