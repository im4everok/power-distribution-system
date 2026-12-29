using Microsoft.Azure.Functions.Worker;
using Microsoft.DurableTask;

namespace Dispatch.Functions.Ping;

/// <summary>The smallest possible workflow. It shows that the workflow engine works.</summary>
public sealed class PingWorkflow
{
    /// <summary>Runs one activity and returns its answer.</summary>
    [Function(nameof(PingWorkflow))]
    public static Task<string> Run([OrchestrationTrigger] TaskOrchestrationContext context) =>
        context.CallActivityAsync<string>(nameof(PingActivity));
}
