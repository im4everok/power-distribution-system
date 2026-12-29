using DurableTask.Core.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.Azure.Functions.Worker;
using Microsoft.DurableTask;
using Microsoft.DurableTask.Client;

namespace Dispatch.Functions.Ping;

/// <summary>Starts a <see cref="PingWorkflow"/> and shows how far it is.</summary>
public sealed class PingEndpoints
{
    private const string Route = "ping/{workflowId}";

    /// <summary>Starts the workflow with the ID from the URL. Answers 409 when that ID was used before.</summary>
    [Function("StartPing")]
    public static async Task<IResult> Start(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = Route)] HttpRequest request,
        [DurableClient] DurableTaskClient workflows,
        string workflowId,
        CancellationToken cancellationToken)
    {
        // By default only a running workflow blocks its ID: a finished one would silently run again.
        StartOrchestrationOptions onlyOnce = new StartOrchestrationOptions(workflowId)
            .WithDedupeStatuses([.. StartOrchestrationOptionsExtensions.ValidDedupeStatuses]);

        try
        {
            await workflows.ScheduleNewOrchestrationInstanceAsync(nameof(PingWorkflow), onlyOnce, cancellationToken);
            return Results.Accepted($"/api/ping/{workflowId}");
        }
        catch (OrchestrationAlreadyExistsException)
        {
            return Results.Conflict(new { error = $"Workflow {workflowId} was already started." });
        }
    }

    /// <summary>Returns the status of the workflow, and its answer once there is one.</summary>
    [Function("GetPing")]
    public static async Task<IResult> Get(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = Route)] HttpRequest request,
        [DurableClient] DurableTaskClient workflows,
        string workflowId,
        CancellationToken cancellationToken)
    {
        OrchestrationMetadata? workflow =
            await workflows.GetInstanceAsync(workflowId, getInputsAndOutputs: true, cancellationToken);

        return workflow is null
            ? Results.NotFound()
            : Results.Ok(new { status = workflow.RuntimeStatus.ToString(), answer = workflow.ReadOutputAs<string>() });
    }
}
