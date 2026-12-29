using Dispatch.Application.Abstractions;
using Dispatch.Domain.Dispatches;
using Microsoft.Extensions.Logging;

namespace Dispatch.Application.ReceiveRequest;

/// <summary>Saves the dispatch for a request that was received.</summary>
public sealed class SaveDispatchHandler(IDispatchStore store, ILogger<SaveDispatchHandler> logger)
{
    /// <summary>Saves the dispatch. It is safe to run twice: the second time changes nothing.</summary>
    public async Task Handle(ReductionRequest request, CancellationToken cancellationToken)
    {
        if (!await store.Add(ReductionDispatch.Create(request), cancellationToken))
        {
            logger.LogInformation("Dispatch {EventId} was already saved by an earlier run", request.EventId);
        }
    }
}
