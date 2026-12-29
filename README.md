# Demand Response Dispatch

When the grid is short of power, large users can help by using less. This practice project takes a grid operator's request,
such as "50 MW less between 17:00 and 19:00", sends an instruction to each company taking part, and records how much
reduction was confirmed.

It is built to learn production-style error handling: what to do when a company doesn't answer, a message arrives twice or
the app crashes halfway. All companies, rules and data are invented.

**Status:** the local environment runs, with an almost empty app: a health check and a small test workflow. The dispatch
itself comes next.

## Roadmap

1. **One request, one company.** An HTTP request starts a workflow that sends one instruction. The company simulator stays
   silent once. The history then shows `Sent → Unknown → Accepted`, and the company has reduced only once.
2. **Messages and crashes.** Requests also arrive through Service Bus. Tests cover failure, retry and replay: a duplicate, a
   crash after sending but before saving, and a message that can never be processed. An operator can settle an Unknown
   instruction by hand.
3. **Several companies.** Other companies cover a shortfall, a dispatch can end partially completed, and the operator can
   cancel while instructions are still being sent.

Later: suppression (deliberately not sending an instruction), changing a running dispatch, and releasing single companies
when too much reduction was confirmed.

## Known limits

- "Accepted" means that a company agreed to reduce. Nothing checks a meter to see whether it did.
- A surplus is recorded and shown to the operator, but not corrected automatically.
- Everything runs locally on emulators. There is no sign-in, UI, SOAP input, payment, long-term archive or Azure deployment.

## How to run

You need the .NET 10 SDK, Docker with at least 4 GB of memory, and Azure Functions Core Tools v4.

```powershell
./start.ps1                    # SQL Server and the emulators; waits until they are ready
cd src/Dispatch.Functions
func start                     # the app, on http://localhost:7071
```

The first run creates `deploy/.env` and `src/Dispatch.Functions/local.settings.json` with a random database password. Both are
git-ignored; the example files next to them show what they contain. Then try, in a second window:

```powershell
Invoke-RestMethod http://localhost:7071/api/health                  # is the database reachable?
Invoke-RestMethod http://localhost:7071/api/ping/my-id -Method Post  # start a workflow
Invoke-RestMethod http://localhost:7071/api/ping/my-id               # see its result
```

<http://localhost:8082> shows the workflows. Starting `my-id` again gives a 409 error: an ID works only once.

| Task | Command, from the root folder |
|---|---|
| Unit tests, without Docker | `dotnet test --project tests/Dispatch.UnitTests` |
| Integration tests, after `./start.ps1` | `dotnet test --project tests/Dispatch.IntegrationTests` |
| Stop the containers, keep the database | `docker compose -f deploy/docker-compose.yml stop` |
| Remove the containers and the database | `docker compose -f deploy/docker-compose.yml down` |

When a required setting is missing, the app names it and stops. The Functions host usually stops within seconds, but
sometimes takes up to a minute.

Measured during the integration tests, the containers used about 1 GB: SQL Server 830 MB, the workflow emulator 115 MB and
Azurite 90 MB. SQL Server is limited to 2 GB, so about 1.6 GB of Docker's memory stays free.

## More

- [Design](docs/dispatch-platform-brief.md): the parts, the statuses and what happens when something fails
- [Decisions](docs/decisions.md) and [ADRs](docs/adr/README.md): what was chosen, and why
