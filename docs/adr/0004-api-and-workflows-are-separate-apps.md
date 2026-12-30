# 0004. DispatchService is an API and a workflow app

- **Status:** Accepted
- **Date:** 2026-12-29
- **Decisions:** D-04, D-06 and D-15 in [decisions.md](../decisions.md)
- **Built so far:** everything. A decision of the operator still only arrives over HTTP.

## Context

Azure Functions runs the workflows ([ADR 0001](0001-durable-functions-for-the-dispatch-workflow.md)), and could serve the
endpoints as well. Then both are always deployed, scaled and stopped together, and the first call after a quiet time can be
slow.

## Decision

DispatchService is two apps:

- **`Dispatch.Api`** (ASP.NET Core) has the endpoints. It checks what comes in, starts a workflow or sends it an event, and reads
  the status from the database. It never changes a dispatch.
- **`Dispatch.Functions`** runs the workflows and has no endpoints. **Only a workflow changes a dispatch.** It also receives the
  messages from Service Bus, and starts a workflow or sends it an event, just as the API does.

They never call each other. They meet in two places: the workflow engine, which passes on starts and events, and the database.
The names of workflows and events are in `Dispatch.Infrastructure`, so that both sides use the same ones.

## Alternatives rejected

- **Endpoints in the Functions app.** One app less, and it worked. But the API then stops whenever the workflows are deployed or
  crash.
- **The API receives the messages.** It would need its own code for retries and for putting broken messages aside. The Service Bus
  trigger of Azure Functions has both. The messages also wait safely in the queue while the workflow app is down.
- **The API saves the operator's decision itself.** The operator would see the result at once. But a decision and a late answer
  from the company could then overwrite each other.
- **The API calls the Functions app.** A request would fail whenever the workflows are down.

## Consequences

- The API accepts requests while the workflow app is down. They wait in the engine until it runs again.
- An answer to a request or a decision only says "received" (202). The caller has to read the dispatch to see what became of it.
- Two apps to start, deploy and watch, and a change to the database can affect both.
