# 0006. Layers as projects, a folder for each use case

- **Status:** Accepted
- **Date:** 2026-12-29
- **Decisions:** D-04, D-16 and D-19 in [decisions.md](../decisions.md)

## Context

DispatchService has two apps ([ADR 0004](0004-api-and-workflows-are-separate-apps.md)). Without fixed layers, checks and
rules end up in endpoints and workflow steps. Soon a request also arrives as a message, and it has to pass exactly the same
checks as one over HTTP. That needs one place that both apps can call.

## Decision

**Layers are projects.** Each one may only use the layers in the last column:

| Project | Has | Uses |
|---|---|---|
| `Dispatch.Domain` | Rules and statuses, in plain C# | Nothing |
| `Dispatch.Application` | For each use case: its input, its checks and its handlers | Domain |
| `Dispatch.Infrastructure` | The database, the workflow engine and the company client | Application, Domain |
| `Dispatch.Api` | Endpoints: HTTP in, one handler call, HTTP out | Application, Domain; Infrastructure only to set it up |
| `Dispatch.Functions` | The workflow, and steps that each call one handler | As above |

**Use cases are folders:** `ReceiveRequest`, `GetDispatch`, `SendInstruction` and `SettleInstruction`. A use case has the same
folder name in every project where it has code. One use case doesn't call the handler of another.

**Three interfaces,** all in `Dispatch.Application`: `IDispatchStore`, `IWorkflowEngine` and `ICompanyClient`. They are the
outside world that a handler needs, and Infrastructure implements them. Nothing else gets an interface just for its layer.

**The workflow stays in `Dispatch.Functions`,** because it is written for Durable Functions. It decides the order and the
retries, and the handlers do the work.

A handler returns what happened as a result, such as `AlreadyReceived`. The endpoint turns that into a status code. Unexpected
failures are exceptions.

A unit test checks the layers, so a wrong reference shows up at once and not only in a review.

## Alternatives rejected

- **Only layers,** with folders such as `Handlers` and `Validators`. One use case is then spread over many folders with unrelated
  code.
- **Only slices,** in one project with everything of a use case together. The least to click through. But nothing stops an endpoint
  from using the database, and the two apps need the same slices.
- **A mediator library** between endpoints and handlers. A direct call does the same, and can be followed with one click.

## Consequences

- A new way in, such as Service Bus, only needs code that reads the message and calls the existing handler.
- Handlers can be tested without Docker.
- One change to a use case can touch four projects, and small use cases have more files than they need.
