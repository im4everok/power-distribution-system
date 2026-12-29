---
paths:
  - "src/DispatchService/Dispatch.Functions/**"
  - "src/DispatchService/Dispatch.Api/**"
  - "src/DispatchService/Dispatch.Application/**"
  - "src/DispatchService/Dispatch.Infrastructure/Workflows/**"
---

# Workflow rules

Why: [ADR 0001](../../docs/adr/0001-durable-functions-for-the-dispatch-workflow.md), D-06 to D-09.

## Workflow (orchestrator) methods

They run again from the start to restore their state, so every run must make the same choices.

- No clock, random values, new GUIDs, environment variables or changing static fields. Use the workflow context for time and
  GUIDs, and pass settings in as input.
- No database, network or file access, and no other I/O. Put it in an activity.
- Wait only on tasks from the workflow context: no `Task.Delay`, `Task.Run` or `ConfigureAwait(false)`.
- Log through the context's replay-safe logger, or each entry appears several times.
- Calling pure `Dispatch.Domain` code is fine.

## Activities

- An activity only calls one handler in `Dispatch.Application`. These rules are for the two together.
- Each one is safe to run twice. Before a write, assume that it may already have happened; let a unique key in the database
  decide, not a separate check.
- An `instructionId` is created once and reused on every resend.
- Start a workflow with all "dedupe" statuses, as `WorkflowEngine` does. By default, the ID of a finished workflow can be started
  again, which would repeat the dispatch.
- A refusal is a return value. Throw only for failures that are worth retrying, or for bugs.

## Failures

- Retries are set only where the workflow calls the activity, always with a maximum.
- No answer is Unknown, never Rejected.
- Cancelling is an event sent to the workflow. Never terminate a workflow to cancel a dispatch.
