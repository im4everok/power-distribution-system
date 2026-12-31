# Demand Response Dispatch

Takes a grid operator's request to use less power, sends instructions to large power users, and records what they confirmed. A practice project for production-style error handling; all companies and data are invented.

> **Status: a request arrives over HTTP or Service Bus; one simulated company gets an instruction, again if it stays silent, and its answer or else an operator decides how the dispatch ends, also after a crash. A message that can't be processed is put aside.** Step 2 of the roadmap in `README.md` is done.

## Repository map

Each folder in `src/` is a service, except `Contracts`, and only `DispatchService` exists yet. In it, layers are projects, and each use case (`ReceiveRequest`, `GetDispatch`, `SendInstruction`, `ReceiveOperatorDecision`) has a folder with the same name in each project (ADR 0006).

- `src/DispatchService/Dispatch.Domain/`: the dispatch, its instructions, their statuses and allowed changes, in plain C#; later the allocation.
- `src/DispatchService/Dispatch.Application/`: for each use case its input, checks and handlers. `Abstractions/` has the interfaces for the database, the workflow engine and the companies.
- `src/DispatchService/Dispatch.Infrastructure/`: implements those: `Database/` (with migrations), `Workflows/`, `Companies/`. Also the check for missing settings.
- `src/DispatchService/Dispatch.Api/`: the endpoints and the health check. Starts workflows, never runs them.
- `src/DispatchService/Dispatch.Functions/`: the Azure Functions app: the workflow in `Workflows/`, and its steps and the Service Bus trigger in the folders of the use cases.
- `src/Contracts/Dispatch.Contracts/`: the messages between services.
- `src/CompanySimulator/`: a test tool. Plays a company, and refuses, fails or stays silent on demand.
- `tests/DispatchService/Dispatch.UnitTests/`, `tests/DispatchService/Dispatch.IntegrationTests/`: see `.claude/rules/testing.md`.
- `start.ps1`, `deploy/`: SQL Server and the emulators, with the queues in `servicebus-queues.json`.
- `tools/`: `SendChangeLoad.cs` sends a message by hand, `ShowDeadLetters.cs` shows the ones that were put aside.
- `task.md`: the original practice task and first design sketch. Superseded by the designs in `docs/`.
- `README.md`: for users and reviewers. Update it when behaviour, settings or limits change.
- `docs/`: `dispatch-platform-brief.md` (the design we build), `system-design.md` (the full design with separate services, where the roadmap leads), `decisions.md` (D-xx), `adr/` (the few choices that are costly to change), `agents/` (settings for agent skills).
- `.claude/rules/`: `quality-level.md`, `architecture.md`, `coding-standards.md` and `testing.md` always load. Rules for one area get their own file with `paths:`, and load only for matching files.

## Build, test, run

| Task | Command |
|---|---|
| Start the containers | `./start.ps1` (PowerShell; needs Docker) |
| Build | `dotnet build Dispatch.slnx` |
| Add a migration | `dotnet ef migrations add <Name> --project src/DispatchService/Dispatch.Infrastructure --output-dir Database/Migrations`, then `./start.ps1` |
| Unit tests | `dotnet test --project tests/DispatchService/Dispatch.UnitTests` |
| Integration tests | `dotnet test --project tests/DispatchService/Dispatch.IntegrationTests` (needs the containers and Core Tools v4) |
| Run | `dotnet run --project src/DispatchService/Dispatch.Api`, `func start` in `src/DispatchService/Dispatch.Functions`, and `dotnet run --project src/CompanySimulator` |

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

- **The architecture is pinned in `docs/adr/`.** When a step needs a choice that the ADRs don't answer, or would go against one, stop and ask before building. Add an open question to "Not decided yet" in `docs/adr/README.md`; never fill it in yourself.
- Before changing structure, contracts, error handling or dependencies, check `docs/adr/README.md` and `docs/decisions.md`.
- Record a new choice as a row in `docs/decisions.md`, but only if it affects callers, the structure or the dependencies. Leave out small details. Write an ADR (template `docs/adr/0000-template.md`) only if replacing the choice would take more than 1-2 days or break callers. When a decision changes, edit its row or ADR; git keeps the old text. An ADR may be ahead of the code: "Built so far" says how far the code is.
- No new dependency without a recorded decision. Check its current version first.
- **One home per fact.** Rules say what to do; ADRs and decisions hold the reasons. Link instead of copying.

## Don'ts

- No secrets in code, config, logs, error messages or commits.
- No code, data or texts from an employer or client.
- Don't commit, push or open PRs unless asked.
