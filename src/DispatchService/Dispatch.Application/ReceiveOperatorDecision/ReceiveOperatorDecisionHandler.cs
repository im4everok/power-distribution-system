using Dispatch.Application.Abstractions;
using Dispatch.Domain.Dispatches;

namespace Dispatch.Application.ReceiveOperatorDecision;

/// <summary>Takes the operator's decision about an instruction that the company gave no usable answer to.</summary>
public sealed class ReceiveOperatorDecisionHandler(IDispatchStore store, IWorkflowEngine workflows)
{
    /// <summary>
    /// Checks the decision and passes it to the workflow, which saves it. Only the workflow changes a dispatch, so an answer
    /// from the company that comes first can't be overwritten.
    /// </summary>
    public async Task<ReceiveOperatorDecisionResult> Handle(
        string eventId, Guid instructionId, OperatorDecisionInput input, CancellationToken cancellationToken)
    {
        if (!ReductionRequest.IsValidEventId(eventId))
        {
            return new ReceiveOperatorDecisionResult.RequestNotFound();
        }

        ReductionDispatch? dispatch = await store.Find(eventId, cancellationToken);
        CompanyInstruction? instruction =
            dispatch?.Instructions.SingleOrDefault(candidate => candidate.InstructionId == instructionId);
        if (dispatch is null || instruction is null)
        {
            return new ReceiveOperatorDecisionResult.InstructionNotFound();
        }

        Dictionary<string, string[]> errors = input.Validate(instruction.AmountMw);
        if (errors.Count > 0)
        {
            return new ReceiveOperatorDecisionResult.Invalid(errors);
        }

        if (instruction.Status != InstructionStatus.Unknown)
        {
            return new ReceiveOperatorDecisionResult.NotUnknown(instruction.Status);
        }

        // The operator has to know when a decision had no effect, so a stopped workflow is a result of its own.
        return await workflows.SendOperatorDecision(dispatch.EventId, instructionId, input.ToDecision(), cancellationToken)
            ? new ReceiveOperatorDecisionResult.Received(dispatch.EventId, instructionId)
            : new ReceiveOperatorDecisionResult.WorkflowStopped();
    }
}
