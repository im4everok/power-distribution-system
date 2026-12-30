namespace Dispatch.Infrastructure.Workflows;

/// <summary>
/// How the API and the workflows find each other. The engine only knows these names, so both sides have to use the same ones.
/// </summary>
public static class WorkflowNames
{
    /// <summary>Handles one request from start to end.</summary>
    public const string Dispatch = "DispatchWorkflow";

    /// <summary>The event that brings the operator's decision about one instruction to its dispatch workflow.</summary>
    public static string GetOperatorDecisionEventName(Guid instructionId) => $"OperatorDecision-{instructionId}";
}
