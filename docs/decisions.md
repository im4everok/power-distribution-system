# Decisions

What we chose and why, as it is now. Choices that are costly to change have an [ADR](adr/README.md). When a decision changes,
edit its row: git keeps the old text. Numbers aren't reused, so a missing one was dropped or replaced.

| ID | Decision | Why |
|---|---|---|
| D-01 | Rules for AI agents are in `.claude/rules/`, next to a short `CLAUDE.md`. | `CLAUDE.md` loads in every session, so it has to stay short. |
| D-02 | The agent explains a feature and waits for agreement before it writes code, and waits for approval before every commit. | A person decides what gets built and committed, and understands it. |
| D-03 | The quality level is product-grade for failure handling, logging and failure tests, and simple for the rest. | Production error handling is what this project is for. The rest would take time away from it. |
| D-04 | DispatchService is five projects: `Dispatch.Domain`, `Dispatch.Application`, `Dispatch.Infrastructure`, and the apps `Dispatch.Api` and `Dispatch.Functions` ([ADR 0006](adr/0006-layered-vertical-slices.md)). `CompanySimulator` shares nothing. | The two apps share the rules, the checks and the database. The simulator has to be a separate process to be able to fail on its own. |
| D-05 | SQL Server with EF Core 10. | SQL Server is the database to practise, and the Service Bus emulator needs it anyway. EF Core 11 needs .NET 11; this project is on .NET 10. |
| D-06 | A request starts the workflow, with the event ID as its ID, and the workflow saves the dispatch as its first step. There is no outbox. | Starting the workflow is then the only write, so a crash can't leave a saved request that nobody works on. An ID is refused for good, also after its workflow has finished; the default would run it again. |
| D-07 | Every instruction has its own ID, reused on every resend. No answer, or one that makes no sense, means Unknown, not Rejected. | Nobody then knows whether the company acted, and Rejected would claim that it did not. The ID lets it recognise a repeat and act once. |
| D-08 | Only the workflow retries calls to companies; the HTTP client doesn't. | Retries in two places multiply, and make it unclear who sent what. |
| D-09 | The workflow handles a shortfall itself. The broker only carries requests in; no events are published. | The workflow already knows the target, the replies and the time left. An event to ourselves adds delay and possible duplicates, and nobody else needs one yet. |
| D-10 | Tests that need Docker fail when it is off; they are never skipped. | A skipped test looks like a passing run. |
| D-11 | EF Core migrations create the tables. `start.ps1` applies them with the `dotnet-ef` tool, pinned in `dotnet-tools.json`; the app doesn't. | The tables change together with the code. The app can then start while the database is down, and says so in its health check. |
| D-12 | A repeated `eventId` always gets a 409, also when the request is identical. | It is the simplest, and a changed amount is never silently ignored. The sender has to read it as "already received", not as a failure. |
| D-13 | An instruction is saved as Sent just before it is sent, in a step of its own. | After a crash there may be a record of an instruction that never left, but never a company that acts without a record. |
| D-15 | The API reaches the workflow engine through `Microsoft.DurableTask.Client.AzureManaged`. | It is the client that the Functions packages use themselves, in the same version. |
| D-16 | The domain itself refuses a confirmation of more MW than was asked, or of nothing. Companies' answers and operators' decisions are checked with the same rule before that, to give a clear reason. | A new way in, such as a message, can't skip the rule. |
| D-17 | Companies are asked in order of what they can still reduce, largest first, and by name when that is equal. Each is asked for what is missing, at most its capacity, until the round covers the target. All in a round are asked at once. The next round asks companies that weren't asked yet for what is still missing. | It asks as few companies as possible, and the workflow makes the same choice when it runs again. An invented rule: no real market works exactly like this. |
| D-18 | An Unknown instruction counts as 0 MW, so other companies are asked for that amount. The dispatch ends only when every instruction is settled, if needed by the operator. | The amount is secured without waiting for a person, and the end result never changes afterwards. The price is a possible surplus, which is recorded. |
| D-19 | `Dispatch.Application` uses `Microsoft.Extensions.Logging.Abstractions`, and `Dispatch.Infrastructure` uses `Microsoft.Extensions.Http`. | They are the logging and HTTP client that both apps already get from .NET. A library has to name them itself. |
