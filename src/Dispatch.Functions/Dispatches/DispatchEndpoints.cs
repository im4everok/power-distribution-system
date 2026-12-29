using System.Text.Json;
using Dispatch.Domain.Dispatches;
using Dispatch.Functions.Database;
using Dispatch.Functions.Errors;
using DurableTask.Core.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.Azure.Functions.Worker;
using Microsoft.DurableTask;
using Microsoft.DurableTask.Client;

namespace Dispatch.Functions.Dispatches;

/// <summary>Lets the grid operator send a request, and see what became of it.</summary>
public sealed class DispatchEndpoints(DispatchDbContext database, TimeProvider clock)
{
    private static readonly TimeSpan WorkflowEngineTimeout = TimeSpan.FromSeconds(10);

    /// <summary>Starts a workflow for a valid request. Answers 409 when the event ID was used before.</summary>
    [Function("ReceiveDispatchRequest")]
    public async Task<IResult> Receive(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "dispatches")] HttpRequest httpRequest,
        [DurableClient] DurableTaskClient workflows,
        FunctionContext context,
        CancellationToken cancellationToken)
    {
        DispatchRequestBody? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<DispatchRequestBody>(
                httpRequest.Body, JsonSerializerOptions.Web, cancellationToken);
        }
        catch (JsonException exception)
        {
            return Results.Problem(
                $"The body isn't valid JSON, or has a value of the wrong type at {exception.Path ?? "$"}.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        Dictionary<string, string[]> errors = (body ?? new DispatchRequestBody(null, null, null, null)).Validate();
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        ReductionRequest request = body!.ToRequest(clock.GetUtcNow());
        context.SetEventId(request.EventId);
        return await Start(workflows, request, cancellationToken);
    }

    /// <summary>Returns the dispatch with its history, or tells that it was received but isn't saved.</summary>
    [Function("GetDispatch")]
    public async Task<IResult> Get(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "dispatches/{eventId}")] HttpRequest httpRequest,
        [DurableClient] DurableTaskClient workflows,
        string eventId,
        FunctionContext context,
        CancellationToken cancellationToken)
    {
        if (!DispatchRequestBody.IsValidEventId(eventId))
        {
            return NotFound();
        }

        context.SetEventId(eventId);
        ReductionDispatch? dispatch = await database.FindDispatch(eventId, cancellationToken);
        if (dispatch is not null)
        {
            return Results.Ok(DispatchView.From(dispatch));
        }

        using CancellationTokenSource timeout = StartTimeout(cancellationToken);
        OrchestrationMetadata? workflow = await workflows.GetInstanceAsync(eventId, timeout.Token);
        return workflow?.RuntimeStatus switch
        {
            null => NotFound(),
            OrchestrationRuntimeStatus.Failed => Results.Ok(UnsavedDispatchView.NotSaved(eventId)),
            _ => Results.Ok(UnsavedDispatchView.Received(eventId)),
        };
    }

    private static async Task<IResult> Start(
        DurableTaskClient workflows, ReductionRequest request, CancellationToken cancellationToken)
    {
        string statusUrl = $"/api/dispatches/{request.EventId}";
        StartOrchestrationOptions onlyOnce = new StartOrchestrationOptions(request.EventId)
            .WithDedupeStatuses([.. StartOrchestrationOptionsExtensions.ValidDedupeStatuses]);
        using CancellationTokenSource timeout = StartTimeout(cancellationToken);

        try
        {
            await workflows.ScheduleNewOrchestrationInstanceAsync(nameof(DispatchWorkflow), request, onlyOnce, timeout.Token);
            return Results.Accepted(statusUrl, UnsavedDispatchView.Received(request.EventId));
        }
        catch (OrchestrationAlreadyExistsException)
        {
            return Results.Problem(
                $"A request with eventId {request.EventId} was already received, so this one changed nothing. See {statusUrl}.",
                statusCode: StatusCodes.Status409Conflict);
        }
    }

    private static IResult NotFound() =>
        Results.Problem("No request with this eventId was received.", statusCode: StatusCodes.Status404NotFound);

    // The workflow engine has no timeout of its own: without this one, a caller would wait as long as it hangs.
    private static CancellationTokenSource StartTimeout(CancellationToken cancellationToken)
    {
        CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(WorkflowEngineTimeout);
        return timeout;
    }
}
