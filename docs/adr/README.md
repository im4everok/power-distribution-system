# Architecture Decision Records

The choices that shape this project: what we chose, why, and what we rejected.

A choice gets an ADR only if replacing it would take more than 1-2 days, or would break callers.
Everything else is a row in [decisions.md](../decisions.md). How to work with the code is in `.claude/rules/`.

| # | Decision |
|---|---|
| [0001](0001-durable-functions-for-the-dispatch-workflow.md) | Durable Functions run the dispatch workflow |

**A decision changes:** edit its ADR, so that it always describes the current code. Git keeps the old text.

**A new decision:** copy [0000-template.md](0000-template.md) and add it to the table. Numbers start at 0001 and aren't reused.
