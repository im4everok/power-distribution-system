namespace Dispatch.Api.ReceiveOperatorDecision;

/// <summary>What the operator sees right after sending a decision, before the workflow has saved it.</summary>
internal sealed record ReceivedOperatorDecisionView(string EventId, Guid InstructionId, string Message)
{
    /// <summary>The workflow is going to save the decision, unless something else settles the instruction first.</summary>
    public static ReceivedOperatorDecisionView For(string eventId, Guid instructionId) =>
        new(
            eventId,
            instructionId,
            "The decision was received. It counts unless the company answers or another decision arrives first: read the " +
            "dispatch to see the outcome.");
}
