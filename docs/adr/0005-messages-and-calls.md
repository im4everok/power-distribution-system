# 0005. Orders go as messages, questions as calls

- **Status:** Accepted
- **Date:** 2026-12-29
- **Decisions:** D-06, D-08 and D-09 in [decisions.md](../decisions.md)
- **Built so far:** nothing. Requests still arrive over HTTP, straight at DistributionService.

## Context

No command may be lost or carried out twice, also when a service is down or crashes halfway. A service that shows a status, or
waits for a client's answer, has no use for a reply that comes at some later moment.

## Decision

| From → to | What | How |
|---|---|---|
| ControlPlane → DistributionService | Requests, changes, cancellations and decisions | A message over Service Bus |
| ControlPlane → DistributionService | "What is the status?" | An HTTP call |
| DistributionService → HardwareMap | An instruction to a client | An HTTP call. The workflow needs the answer to go on |

- **Outbox in ControlPlane.** It saves the request and its message together, and sends the message afterwards. So a crash can't
  leave a saved request without a message.
- **No outbox in DistributionService.** It publishes nothing, and starting the workflow is its only write.
- **Every message may arrive twice.** The `eventId` is the ID of the workflow, so a second start is refused. A second decision
  about the same instruction changes nothing.
- **Only the workflow resends** an instruction, always with the same `instructionId`.
- **A message that can never be processed** goes to the dead-letter queue, where a person looks at it.
- **ControlPlane keeps no copy of the status.** When DistributionService doesn't answer, it says so and doesn't guess.

## Alternatives rejected

- **HTTP calls for everything.** Simpler. But when DistributionService is down, ControlPlane would have to remember and repeat the
  request, which is what an outbox and a broker already do.
- **Messages for everything.** The status would need a copy in ControlPlane that can be out of date, and the workflow would need
  extra steps to match an answer to its instruction.
- **Events after every status change.** Nobody would read them yet.

## Consequences

- Nothing is lost when DistributionService is down: the messages wait.
- ControlPlane can't say at once that DistributionService refused something. The sender finds out by reading the status.
- The outbox needs a table, and a job that sends what is in it.
