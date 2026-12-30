using Dispatch.Application.ReceiveOperatorDecision;
using Dispatch.Application.SendInstruction;
using Dispatch.Domain.Dispatches;
using Dispatch.Functions.SendInstruction;
using Dispatch.Functions.Workflows;
using Microsoft.DurableTask;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Dispatch.UnitTests.Workflows;

/// <summary>
/// Runs the dispatch workflow without an engine: the company gives the prepared answers, one per try, and the waits take no
/// time. Records what the workflow did.
/// </summary>
internal sealed class FakeWorkflowContext(params CompanyAnswer[] answers) : TaskOrchestrationContext
{
    private readonly Queue<CompanyAnswer> remainingAnswers = new(answers);
    private readonly TaskCompletionSource<OperatorDecision> decision = new();
    private DateTime now = new(2026, 1, 15, 12, 0, 0, DateTimeKind.Utc);

    /// <summary>The instructions that were sent, repeats included.</summary>
    public List<InstructionToSend> Sent { get; } = [];

    /// <summary>The answers that were saved.</summary>
    public List<ReceivedAnswer> Saved { get; } = [];

    /// <summary>The operator's decisions that were saved.</summary>
    public List<ReceivedOperatorDecision> SavedDecisions { get; } = [];

    /// <summary>The waits between the tries, in seconds.</summary>
    public List<double> WaitsInSeconds { get; } = [];

    public override TaskName Name => nameof(DispatchWorkflow);

    public override string InstanceId => "evt-1";

    public override ParentOrchestrationInstance? Parent => null;

    public override DateTime CurrentUtcDateTime => now;

    public override bool IsReplaying => false;

    protected override ILoggerFactory LoggerFactory => NullLoggerFactory.Instance;

    public override Task<TResult> CallActivityAsync<TResult>(TaskName name, object? input = null, TaskOptions? options = null)
    {
        object? result = null;
        if (input is InstructionToSend instruction && name.Name == nameof(SendInstructionActivity))
        {
            Sent.Add(instruction);
            result = remainingAnswers.Dequeue();
        }
        else if (input is ReceivedAnswer received)
        {
            Saved.Add(received);
        }
        else if (input is ReceivedOperatorDecision receivedDecision)
        {
            SavedDecisions.Add(receivedDecision);
        }

        return Task.FromResult((TResult)result!);
    }

    public override Task CreateTimer(DateTime fireAt, CancellationToken cancellationToken)
    {
        WaitsInSeconds.Add((fireAt - now).TotalSeconds);
        now = fireAt;
        return Task.CompletedTask;
    }

    /// <summary>Sends the operator's decision to the workflow.</summary>
    public void Decide(OperatorDecision operatorDecision) => decision.SetResult(operatorDecision);

    public override Guid NewGuid() => Guid.NewGuid();

    public override TInput GetInput<TInput>() => throw new NotSupportedException();

    // The engine keeps an event that arrives early, and so does this.
    public override async Task<T> WaitForExternalEvent<T>(string eventName, CancellationToken cancellationToken = default) =>
        (T)(object)await decision.Task;

    public override void SendEvent(string instanceId, string eventName, object payload) => throw new NotSupportedException();

    public override void SetCustomStatus(object? customStatus) => throw new NotSupportedException();

    public override Task<TResult> CallSubOrchestratorAsync<TResult>(
        TaskName orchestratorName, object? input = null, TaskOptions? options = null) => throw new NotSupportedException();

    public override void ContinueAsNew(object? newInput = null, bool preserveUnprocessedEvents = true) =>
        throw new NotSupportedException();
}
