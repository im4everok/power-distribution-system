namespace Dispatch.Domain.Dispatches;

/// <summary>How far a dispatch is.</summary>
public enum DispatchStatus
{
    /// <summary>The request was received and saved. No company was contacted yet.</summary>
    Requested,

    /// <summary>Companies are being asked to use less power.</summary>
    InProgress,

    /// <summary>The whole amount was confirmed.</summary>
    Completed,

    /// <summary>Only a part of the amount was confirmed, and there is no company left to ask.</summary>
    PartiallyCompleted,

    /// <summary>Nothing was confirmed.</summary>
    Failed,

    /// <summary>The operator stopped the dispatch.</summary>
    Cancelled,
}
