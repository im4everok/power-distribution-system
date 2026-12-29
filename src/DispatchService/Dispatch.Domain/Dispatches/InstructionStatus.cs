namespace Dispatch.Domain.Dispatches;

/// <summary>What is known about one instruction to a company.</summary>
public enum InstructionStatus
{
    /// <summary>Saved just before sending, so it may have reached the company.</summary>
    Sent,

    /// <summary>The company agreed to the whole amount or to a part of it.</summary>
    Accepted,

    /// <summary>The company refused.</summary>
    Rejected,

    /// <summary>There is no usable answer, so the company may or may not have acted.</summary>
    Unknown,
}
