using Dispatch.Infrastructure.Workflows;
using DurableTask.Core.Exceptions;
using Microsoft.DurableTask;
using Microsoft.DurableTask.Client;

namespace Dispatch.Api.Ping;

/// <summary>Starts a test workflow and shows how far it is.</summary>
internal static class PingEndpoints
{
    private const string Route = "/api/ping/{workflowId}";

    extension(IEndpointRouteBuilder routes)
    {
        /// <summary>Adds the endpoints.</summary>
        public void MapPingEndpoints()
        {
            routes.MapPost(Route, Start).WithName("StartPing");
            routes.MapGet(Route, Get).WithName("GetPing");
        }
    }

    /// <summary>Starts the workflow with the ID from the URL. Answers 409 when that ID was used before.</summary>
    private static async Task<IResult> Start(
        string workflowId, DurableTaskClient workflows, CancellationToken cancellationToken)
    {
        // By default only a running workflow blocks its ID: a finished one would silently run again.
        StartOrchestrationOptions onlyOnce = new StartOrchestrationOptions(workflowId)
            .WithDedupeStatuses([.. StartOrchestrationOptionsExtensions.ValidDedupeStatuses]);

        try
        {
            await workflows.ScheduleNewOrchestrationInstanceAsync(WorkflowNames.Ping, onlyOnce, cancellationToken);
            return Results.Accepted($"/api/ping/{workflowId}");
        }
        catch (OrchestrationAlreadyExistsException)
        {
            return Results.Conflict(new { error = $"Workflow {workflowId} was already started." });
        }
    }

    /// <summary>Returns the status of the workflow, and its answer once there is one.</summary>
    private static async Task<IResult> Get(
        string workflowId, DurableTaskClient workflows, CancellationToken cancellationToken)
    {
        OrchestrationMetadata? workflow =
            await workflows.GetInstanceAsync(workflowId, getInputsAndOutputs: true, cancellationToken);

        return workflow is null
            ? Results.NotFound()
            : Results.Ok(new { status = workflow.RuntimeStatus.ToString(), answer = workflow.ReadOutputAs<string>() });
    }
}
