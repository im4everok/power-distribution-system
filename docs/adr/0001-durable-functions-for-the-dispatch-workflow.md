# 0001. Durable Functions run the dispatch workflow

- **Status:** Accepted
- **Date:** 2026-12-28
- **Decisions:** D-06, D-08 and D-09 in [decisions.md](../decisions.md)

## Context

A dispatch takes several steps: send instructions, wait for replies, retry, ask other companies and save the result. The app
can crash between any two of them, and must then continue without losing or repeating an instruction. The project is meant
for practising Azure, there is little time, and its author already knows Durable Functions a little.

## Decision

Azure Functions hosts the workflows, and Durable Functions runs one per dispatch. A separate API starts them ([ADR 0004](0004-api-and-workflows-are-separate-apps.md)). The workflow
method only decides what happens next. Everything that touches the outside world, such as the database or a company's API, is a
separate step (an *activity*). Durable Functions saves the result of each step and continues after the last saved one. Locally, progress is
kept in the Durable Task Scheduler emulator.

An activity can run more than once, for example after a crash just before its result was saved. So each one must be safe to
repeat.

## Alternatives rejected

- **Wolverine.** Gives messaging with an outbox and inbox, and saved state for long processes. It would be a new framework to
  learn, and the order of the steps would be spread over separate handlers.
- **Durable Functions and Wolverine together.** Both would track progress, retry and recover from crashes. After a duplicate,
  it would be hard to tell which of them caused it.
- **Our own status table and background job.** We would have to write and test the crash recovery ourselves.

## Consequences

- The whole process reads from top to bottom in one method, and waiting for a reply or an operator is one line.
- The workflow method is run again from the start to restore its state, so it has [special rules](../../.claude/rules/workflows.md).
- Changing the order of steps can break workflows that are still running.
- Running locally needs Azure Functions Core Tools and extra containers.

**Reconsider when** the app has to run where Azure Functions isn't available.
