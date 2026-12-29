# Architecture Decision Records

The choices that shape this project: what we chose, why, and what we rejected.

A choice gets an ADR only if replacing it would take more than 1-2 days, or would break callers.
Everything else is a row in [decisions.md](../decisions.md). How to work with the code is in `.claude/rules/`.

| # | Decision |
|---|---|
| [0001](0001-durable-functions-for-the-dispatch-workflow.md) | Durable Functions run the dispatch workflow |
| [0002](0002-three-services.md) | Three services, each with one job: ControlPlane, DistributionService and HardwareMap |
| [0003](0003-one-database.md) | One database, and every service has its own tables |
| [0004](0004-api-and-workflows-are-separate-apps.md) | DistributionService is an API and a workflow app |
| [0005](0005-messages-and-calls.md) | Orders go as messages, questions as calls |

The pictures that belong to these are in the [system design](../system-design.md).

## Not decided yet

Nobody has chosen these. They are decided together **before** the step that needs them, not while building it.

| Question | Decide before |
|---|---|
| Which app of DistributionService receives the messages: `Dispatch.Functions` or `Dispatch.Api`? | Service Bus (roadmap step 2) |
| Does the domain itself refuse more MW than was asked? Now only the places where data comes in do | Service Bus |
| Do we write the outbox ourselves, or use a library? | ControlPlane (step 3) |
| Does the database enforce who uses which tables, with a schema and a login for each service? | ControlPlane |
| Do the services share the definition of a message, or does each have its own? | ControlPlane |
| Is it "client" or "company"? The code and the design differ | ControlPlane |

## Changing this list

**A decision changes:** edit its ADR, so that it always says what we want now. Git keeps the old text.
An ADR may be ahead of the code. "Built so far" then says how far the code is.

**A new decision:** copy [0000-template.md](0000-template.md) and add it to the table. Numbers start at 0001 and aren't reused.
