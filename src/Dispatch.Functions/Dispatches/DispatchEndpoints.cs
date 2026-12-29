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

/// <summary>Lets the grid operator send a request, see what became of it, and settle an instruction without an answer.</summary>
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
        (DispatchRequestBody? body, IResult? problem) = await ReadBody<DispatchRequestBody>(httpRequest, cancellationToken);
        if (problem is not null)
        {
            return problem;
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

    /// <summary>
    /// Passes the operator's decision about an Unknown instruction to the workflow, which saves it. Only the workflow changes a
    /// dispatch, so an answer from the company that comes first can't be overwritten.
    /// </summary>
    [Function("SettleInstruction")]
    public async Task<IResult> Settle(
        [HttpTrigger(
            AuthorizationLevel.Anonymous, "post", Route = "dispatches/{eventId}/instructions/{instructionId:guid}/decision")]
        HttpRequest httpRequest,
        [DurableClient] DurableTaskClient workflows,
        string eventId,
        Guid instructionId,
        FunctionContext context,
        CancellationToken cancellationToken)
    {
        (DecisionBody? body, IResult? problem) = await ReadBody<DecisionBody>(httpRequest, cancellationToken);
        if (problem is not null)
        {
            return problem;
        }

        if (!DispatchRequestBody.IsValidEventId(eventId))
        {
            return NotFound();
        }

        context.SetEventId(eventId);
        ReductionDispatch? dispatch = await database.FindDispatch(eventId, cancellationToken);
        CompanyInstruction? instruction =
            dispatch?.Instructions.SingleOrDefault(candidate => candidate.InstructionId == instructionId);
        if (dispatch is null || instruction is null)
        {
            return Results.Problem(
                "No dispatch with this eventId has this instruction.", statusCode: StatusCodes.Status404NotFound);
        }

        Dictionary<string, string[]> errors = (body ?? new DecisionBody(null, null, null, null)).Validate(instruction.AmountMw);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        if (instruction.Status != InstructionStatus.Unknown)
        {
            return Conflict(
                $"The instruction is {instruction.Status}. Only an Unknown one can be settled, so this changed nothing.");
        }

        return await SendDecision(workflows, dispatch.EventId, instructionId, body!.ToDecision(), cancellationToken);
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
            return Conflict(
                $"A request with eventId {request.EventId} was already received, so this one changed nothing. See {statusUrl}.");
        }
    }

    private static async Task<IResult> SendDecision(
        DurableTaskClient workflows,
        string eventId,
        Guid instructionId,
        OperatorDecision decision,
        CancellationToken cancellationToken)
    {
        using CancellationTokenSource timeout = StartTimeout(cancellationToken);

        // A workflow that has stopped never reads the event, so the operator has to know that the decision had no effect.
        OrchestrationMetadata? workflow = await workflows.GetInstanceAsync(eventId, timeout.Token);
        if (workflow is not { IsRunning: true })
        {
            return Conflict("The workflow of this dispatch has stopped, so nothing can save a decision. This changed nothing.");
        }

        string eventName = DispatchWorkflow.GetDecisionEventName(instructionId);
        await workflows.RaiseEventAsync(eventId, eventName, decision, timeout.Token);
        return Results.Accepted($"/api/dispatches/{eventId}", ReceivedDecisionView.For(eventId, instructionId));
    }

    private static async Task<(TBody? Body, IResult? Problem)> ReadBody<TBody>(
        HttpRequest httpRequest, CancellationToken cancellationToken)
        where TBody : class
    {
        try
        {
            return (
                await JsonSerializer.DeserializeAsync<TBody>(httpRequest.Body, JsonSerializerOptions.Web, cancellationToken),
                null);
        }
        catch (JsonException exception)
        {
            return (
                null,
                Results.Problem(
                    $"The body isn't valid JSON, or has a value of the wrong type at {exception.Path ?? "$"}.",
                    statusCode: StatusCodes.Status400BadRequest));
        }
    }

    private static IResult Conflict(string detail) =>
        Results.Problem(detail, statusCode: StatusCodes.Status409Conflict);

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
