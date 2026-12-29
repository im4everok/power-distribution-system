# Architecture rules

What to do. Reasons are in the linked ADRs (`docs/adr/`) and decisions (D-xx, `docs/decisions.md`).

## Before you start

Rules with `paths:` load only once a matching file is touched, which is too late for the first file. Read them yourself **before planning** work in:

- `src/Dispatch.Functions/`, `src/Dispatch.Api/`: `.claude/rules/workflows.md`.

## Structure

- `Dispatch.Api` and `Dispatch.Functions` may use `Dispatch.Infrastructure` and `Dispatch.Domain`, but not each other. They meet
  through the workflow engine and the database.
- `Dispatch.Api` only reads the database. Only a workflow changes a dispatch (ADR 0004).
- `Dispatch.Domain` uses no other project and no infrastructure packages.
- `CompanySimulator` shares no code with the others: they only meet over HTTP.
- Use a folder per feature inside a project. Don't add a project without a recorded decision (D-04).
- Entry points (endpoints, commands, UI) hold no business logic: they map input to one call and map the result back.

## External services

- Company APIs (the simulator) in `Dispatch.Functions`, SQL Server in `Dispatch.Infrastructure`, and Service Bus (step 2). Each has its
  own folder.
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
