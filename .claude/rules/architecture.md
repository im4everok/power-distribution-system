# Architecture rules

What to do. Reasons are in the linked ADRs (`docs/adr/`) and decisions (D-xx, `docs/decisions.md`).

## Before you start

Rules with `paths:` load only once a matching file is touched, which is too late for the first file. Read them yourself **before planning** work in:

- `src/DispatchService/Dispatch.Functions/`, `src/DispatchService/Dispatch.Api/`, `src/DispatchService/Dispatch.Application/`: `.claude/rules/workflows.md`.

## Structure

- **A folder in `src/` is a service** (ADR 0006), with the same folder in `tests/`. A project never references one from another
  service. The only exception is `src/Contracts/Dispatch.Contracts`, with nothing but the messages between services; a new field is always
  optional (ADR 0005). `ServiceBoundaryTests` checks the references.
- ControlPlane and HardwareMap start as one project each, with use case folders inside.
- **In DispatchService, layers are projects:** `Dispatch.Domain` uses nothing, `Dispatch.Application` only the domain, and
  `Dispatch.Infrastructure` implements the interfaces of Application. `LayerTests` checks this. Never weaken these two
  tests to make code fit.
- **A folder per use case,** with the same name in every project where it has code. A use case doesn't call another one's handler.
- Endpoints and workflow steps hold no logic: they map input to one handler call and map the result back.
- Interfaces only for the database, the workflow engine and the companies, in `Dispatch.Application/Abstractions`.
- `Dispatch.Api` and `Dispatch.Functions` use `Dispatch.Infrastructure` only to register and configure it, for the health check and
  for workflow names. They never use each other: they meet through the workflow engine and the database.
- `Dispatch.Api` only reads the database. Only a workflow changes a dispatch (ADR 0004).
- `CompanySimulator` shares no code with the others: they only meet over HTTP.
- Don't add a project without a recorded decision (D-04).

## External services

- Company APIs (the simulator), SQL Server and the workflow engine each have a folder in `Dispatch.Infrastructure`.
  `Dispatch.Functions` receives the Service Bus messages, and maps them to the same input as the API does.
- Their types and quirks stay inside their own adapter.
- What comes from outside is untrusted: validate it before use.

## Errors

- Map errors in **one** place per app, not in every endpoint.
- Expected failures give a clear message. Unexpected ones are generic, with no stack trace.
- Catch only there, at adapter boundaries, or for a specific expected failure. Never catch plain `Exception` elsewhere.

## Configuration and logging

- Check required settings at startup and stop with a clear message if one is missing.
- Secrets come from environment variables, or locally from the git-ignored `local.settings.json`,
  `appsettings.Development.json` and `.env`. Commit an example of each without passwords.
- Never log secrets or the content that users submit.

## Out of scope

- What "Known limits" and "Later" in `README.md` list. Don't build it without asking.
