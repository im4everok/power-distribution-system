# Architecture Decision Records

The choices that shape this project: what we chose, why, and what we rejected.

A choice gets an ADR only if replacing it would take more than 1-2 days, or would break callers.
Everything else is a row in [decisions.md](../decisions.md). How to work with the code is in `.claude/rules/`.

| # | Decision |
|---|---|
| [0001](0001-durable-functions-for-the-dispatch-workflow.md) | Durable Functions run the dispatch workflow |
| [0002](0002-three-services.md) | Three services, each with one job: ControlPlane, DispatchService and HardwareMap |
| [0003](0003-one-database.md) | One database, and every service has its own tables |
| [0004](0004-api-and-workflows-are-separate-apps.md) | DispatchService is an API and a workflow app |
| [0005](0005-messages-and-calls.md) | Orders go as messages, questions as calls |
| [0006](0006-layered-vertical-slices.md) | A folder for each service, layers as projects, a folder for each use case |

The pictures that belong to these are in the [system design](../system-design.md).

## Not decided yet

A question that these ADRs don't answer goes here. It is decided together **before** the step that needs it, not while building.

- **Do cancellations and decisions get their own queues, or share `change-load`?** With separate queues, a cancellation can overtake
  the request that it belongs to. Needed before ControlPlane sends more than requests (roadmap step 3).

## Changing this list

**A decision changes:** edit its ADR, so that it always says what we want now. Git keeps the old text.
An ADR may be ahead of the code. "Built so far" then says how far the code is.

**A new decision:** copy [0000-template.md](0000-template.md) and add it to the table. Numbers start at 0001 and aren't reused.
