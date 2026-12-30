# 0005. Orders go as messages, questions as calls

- **Status:** Accepted
- **Date:** 2026-12-29
- **Decisions:** D-06, D-08 and D-09 in [decisions.md](../decisions.md)
- **Built so far:** `Dispatch.Contracts` with one message, `ChangeLoad`, and DispatchService receives it. Nobody sends it yet, except
  the tests and `tools/SendChangeLoad.cs`. Requests can still go straight to DispatchService over HTTP.

## Context

No command may be lost or carried out twice, also when a service is down or crashes halfway. A service that shows a status, or
waits for a company's answer, has no use for a reply that comes at some later moment.

## Decision

| From → to | What | How |
|---|---|---|
| ControlPlane → DispatchService | Requests, changes, cancellations and decisions | A message over Service Bus |
| ControlPlane → DispatchService | "What is the status?" | An HTTP call |
| DispatchService → HardwareMap | An instruction to a company | An HTTP call. The workflow needs the answer to go on |

- **Outbox in ControlPlane.** It saves the request and its message together, and sends the message afterwards. So a crash can't
  leave a saved request without a message. We write it ourselves: one table, and one job that sends what is in it.
- **The messages are defined in one shared project,** `Dispatch.Contracts`. It stands for the NuGet package that separate teams
  would use, so it has only the messages: no rules, and nothing about how a service works inside. A new field is always optional,
  because the sender and the receiver aren't updated at the same moment.
- **No outbox in DispatchService.** It publishes nothing, and starting the workflow is its only write.
- **Every message may arrive twice.** The `eventId` is the ID of the workflow, so a second start is refused. A second decision
  about the same instruction changes nothing.
- **Only the workflow resends** an instruction, always with the same `instructionId`.
- **A message that can never be processed** goes to the dead-letter queue, where a person looks at it.
- **ControlPlane keeps no copy of the status.** When DispatchService doesn't answer, it says so and doesn't guess.

## Alternatives rejected

- **HTTP calls for everything.** Simpler. But when DispatchService is down, ControlPlane would have to remember and repeat the
  request, which is what an outbox and a broker already do.
- **Messages for everything.** The status would need a copy in ControlPlane that can be out of date, and the workflow would need
  extra steps to match an answer to its instruction.
- **A topic instead of a queue.** A topic gives every subscriber its own copy, but a request must be carried out by one receiver.
  A second subscriber could then handle it again, and without any subscriber it would disappear. A topic fits once we publish
  events that several services want.
- **Events after every status change.** Nobody would read them yet.
- **Each service has its own definition of a message.** The services would share nothing at all. But a difference between the two
  would only show when a message can't be read.
- **A library for the outbox,** such as Wolverine or MassTransit. A new framework to learn, for one table and one job.

## Consequences

- Nothing is lost when DispatchService is down: the messages wait.
- ControlPlane can't say at once that DispatchService refused something. The sender finds out by reading the status.
- The outbox needs a table, a job, and tests for a crash between sending a message and marking it as sent.
- A change to a message touches all services that use it.
