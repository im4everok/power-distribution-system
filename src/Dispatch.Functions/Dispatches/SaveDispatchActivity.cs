using Dispatch.Domain.Dispatches;
using Dispatch.Functions.Errors;
using Dispatch.Infrastructure.Database;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Dispatch.Functions.Dispatches;

/// <summary>Saves a new dispatch together with its first history entry.</summary>
public sealed class SaveDispatchActivity(DispatchDbContext database, ILogger<SaveDispatchActivity> logger)
{
    /// <summary>Saves the dispatch. It is safe to run twice: the second time changes nothing.</summary>
    [Function(nameof(SaveDispatchActivity))]
    public async Task Run(
        [ActivityTrigger] ReductionRequest request, FunctionContext context, CancellationToken cancellationToken)
    {
        context.SetEventId(request.EventId);
        database.Dispatches.Add(ReductionDispatch.Create(request));

        try
        {
            // One call is one transaction, so the dispatch and its history entry are saved together or not at all.
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsDuplicateKey(exception))
        {
            logger.LogInformation("Dispatch {EventId} was already saved by an earlier run", request.EventId);
        }
    }

    private static bool IsDuplicateKey(DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: 2601 or 2627 };
}
