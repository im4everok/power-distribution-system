using Dispatch.Application.Abstractions;
using Dispatch.Domain.Dispatches;
using DurableTask.Core.Exceptions;
using Microsoft.DurableTask;
using Microsoft.DurableTask.Client;

namespace Dispatch.Infrastructure.Workflows;

/// <summary>Reaches the workflows through Durable Functions.</summary>
internal sealed class WorkflowEngine(DurableTaskClient client) : IWorkflowEngine
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    /// <inheritdoc/>
    public async Task<bool> Start(ReductionRequest request, CancellationToken cancellationToken)
    {
        // By default only a running workflow blocks its ID: a finished one would silently run again.
        StartOrchestrationOptions onlyOnce = new StartOrchestrationOptions(request.EventId)
            .WithDedupeStatuses([.. StartOrchestrationOptionsExtensions.ValidDedupeStatuses]);
        using CancellationTokenSource timeout = StartTimeout(cancellationToken);

        try
        {
            await client.ScheduleNewOrchestrationInstanceAsync(WorkflowNames.Dispatch, request, onlyOnce, timeout.Token);
            return true;
        }
        catch (OrchestrationAlreadyExistsException)
        {
            return false;
        }
    }

    /// <inheritdoc/>
    public async Task<WorkflowState> FindState(string eventId, CancellationToken cancellationToken)
    {
        using CancellationTokenSource timeout = StartTimeout(cancellationToken);
        OrchestrationMetadata? workflow = await client.GetInstanceAsync(eventId, timeout.Token);

        return workflow?.RuntimeStatus switch
        {
            null => WorkflowState.NotFound,
            OrchestrationRuntimeStatus.Failed => WorkflowState.Failed,
            _ => WorkflowState.Started,
        };
    }

    /// <inheritdoc/>
    public async Task<bool> SendOperatorDecision(
        string eventId, Guid instructionId, OperatorDecision decision, CancellationToken cancellationToken)
    {
        using CancellationTokenSource timeout = StartTimeout(cancellationToken);

        // The engine accepts an event for a workflow that has finished, and silently loses it.
        OrchestrationMetadata? workflow = await client.GetInstanceAsync(eventId, timeout.Token);
        if (workflow is not { IsRunning: true })
        {
            return false;
        }

        await client.RaiseEventAsync(eventId, WorkflowNames.GetOperatorDecisionEventName(instructionId), decision, timeout.Token);
        return true;
    }

    // The engine has no timeout of its own: without this one, a caller would wait as long as it hangs.
    private static CancellationTokenSource StartTimeout(CancellationToken cancellationToken)
    {
        CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);
        return timeout;
    }
}
