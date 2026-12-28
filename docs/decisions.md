# Decisions

What we chose and why, as it is now. Choices that are costly to change have an [ADR](adr/README.md). When a decision changes,
edit its row: git keeps the old text. Numbers aren't reused, so a missing one was dropped or replaced.

| ID | Decision | Why |
|---|---|---|
| D-01 | Rules for AI agents are in `.claude/rules/`, next to a short `CLAUDE.md`. | `CLAUDE.md` loads in every session, so it has to stay short. |
| D-02 | The agent explains a feature and waits for agreement before it writes code, and waits for approval before every commit. | A person decides what gets built and committed, and understands it. |
