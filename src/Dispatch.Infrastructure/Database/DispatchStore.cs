using Dispatch.Application.Abstractions;
using Dispatch.Domain.Dispatches;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Dispatch.Infrastructure.Database;

/// <summary>Keeps the dispatches in SQL Server.</summary>
internal sealed class DispatchStore(DispatchDbContext database) : IDispatchStore
{
    /// <inheritdoc/>
    public async Task<bool> Add(ReductionDispatch dispatch, CancellationToken cancellationToken)
    {
        database.Dispatches.Add(dispatch);

        try
        {
            // One call is one transaction, so the dispatch and its history entry are saved together or not at all.
            await database.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (IsDuplicateKey(exception))
        {
            return false;
        }
    }

    /// <inheritdoc/>
    public Task<ReductionDispatch?> Find(string eventId, CancellationToken cancellationToken) =>
        database.Dispatches
            .AsNoTracking()
            .AsSingleQuery()
            .Include(dispatch => dispatch.History
                .OrderBy(change => EF.Property<long>(change, DispatchDbContext.HistoryIdColumn)))
            .Include(dispatch => dispatch.Instructions)
            .ThenInclude(instruction => instruction.History
                .OrderBy(change => EF.Property<long>(change, DispatchDbContext.HistoryIdColumn)))
            .SingleOrDefaultAsync(dispatch => dispatch.EventId == eventId, cancellationToken);

    /// <inheritdoc/>
    public Task<ReductionDispatch> LoadForChange(string eventId, CancellationToken cancellationToken) =>
        database.Dispatches
            .Include(dispatch => dispatch.Instructions)
            .SingleAsync(dispatch => dispatch.EventId == eventId, cancellationToken);

    /// <inheritdoc/>
    public Task SaveChanges(CancellationToken cancellationToken) => database.SaveChangesAsync(cancellationToken);

    private static bool IsDuplicateKey(DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: 2601 or 2627 };
}
