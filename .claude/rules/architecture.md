# Architecture rules

What to do. Reasons are in the linked ADRs (`docs/adr/`) and decisions (D-xx, `docs/decisions.md`).

## Before you start

Rules with `paths:` load only once a matching file is touched, which is too late for the first file. Read them yourself **before planning** work in:

- {{folder: its rules file. Remove this section while there are none.}}

## Structure

- {{Which projects or folders exist, and which may use which.}}
- Start with one project and a folder per feature. Split off a project when a second app needs the code.
- Entry points (endpoints, commands, UI) hold no business logic: they map input to one call and map the result back.

## External services

- {{Which ones, and where their code lives.}}
- Their types and quirks stay inside their own adapter.
- What comes from outside is untrusted: validate it before use.

## Errors

- Map errors in **one** place per app, not in every endpoint.
- Expected failures give a clear message. Unexpected ones are generic, with no stack trace.
- Catch only there, at adapter boundaries, or for a specific expected failure. Never catch plain `Exception` elsewhere.

## Configuration and logging

- Check required settings at startup and stop with a clear message if one is missing.
- Secrets come from environment variables or user secrets, never from a settings file.
- Never log secrets or the content that users submit.

## Out of scope

- {{What this project deliberately leaves out.}}
