# {{Project name}}

{{What it does and for whom, in one or two sentences.}}

> **Status: not set up.** Run the `new-project` skill before any other work. Application code starts after setup.

## Repository map

- {{`src/...`: what it holds. One line per project or main folder, tests included.}}
- `README.md`: for users and reviewers. Update it when behaviour, settings or limits change.
- `docs/`: `decisions.md` (D-xx), `adr/` (the few choices that are costly to change), `agents/` (settings for agent skills).
- `.claude/rules/`: `quality-level.md`, `architecture.md`, `coding-standards.md` and `testing.md` always load. Rules for one area get their own file with `paths:`, and load only for matching files.

## Build, test, run

| Task | Command |
|---|---|
| Build | {{command}} |
| Test | {{command}} |
| Run | {{command, and what it needs}} |

## Workflow

Tickets are local files in `.scratch/<feature>/issues/` (git-ignored); see `docs/agents/issue-tracker.md`. Triage labels are the five defaults, unchanged. Skills that look for domain docs: see `docs/agents/domain.md`.

**Explain, agree, build.** Before a new feature, explain in plain words what it does and why it is needed, and propose the smallest useful step. Write code once the user has agreed to that step. A pasted brief or plan is material to discuss, not a go-ahead.

One agent per ticket, test-first where possible.

**Quality level.** Build to the level set in `.claude/rules/quality-level.md`, simple or product-grade. Say which one applies when you propose a step.

**Definition of done**

- The build and the tests pass. Show the output, and name anything that wasn't tested.
- Then **stop before committing**: summarise the changes and wait for explicit approval. This overrides any skill that says to commit.
- The Matt Pocock `code-review` skill compares commits, so it misses uncommitted work. Review the working tree instead: `git add -N .`, then `git diff <base>`.

## Decisions

- Before changing structure, contracts, error handling or dependencies, check `docs/adr/README.md` and `docs/decisions.md`.
- Record a new choice as a row in `docs/decisions.md`, but only if it affects callers, the structure or the dependencies. Leave out small details. Write an ADR (template `docs/adr/0000-template.md`) only if replacing the choice would take more than 1-2 days or break callers. When a decision changes, edit its row or ADR so that it describes the current code; git keeps the old text.
- No new dependency without a recorded decision. Check its current version first.
- **One home per fact.** Rules say what to do; ADRs and decisions hold the reasons. Link instead of copying.

## Don'ts

- No secrets in code, config, logs, error messages or commits.
- No code, data or texts from an employer or client.
- Don't commit, push or open PRs unless asked.
