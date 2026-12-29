namespace Dispatch.Application.Abstractions;

/// <summary>What became of the workflow of a request.</summary>
public enum WorkflowState
{
    /// <summary>No workflow was ever started for this event ID.</summary>
    NotFound,

    /// <summary>The workflow was started.</summary>
    Started,

    /// <summary>The workflow gave up.</summary>
    Failed,
}
