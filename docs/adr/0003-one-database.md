# 0003. One database, and every service has its own tables

- **Status:** Accepted
- **Date:** 2026-12-29
- **Built so far:** the database with the tables of DistributionService.

## Context

Separate services often get separate databases, so that nobody can depend on another one's tables. That also means more to
run, back up and pay for, and this system is small.

## Decision

The three services share one SQL Server database. Each has its own tables, and is the only one that reads or changes them. A
service that needs something from another one asks for it through its API, or sends it a message. That also holds for a quick
look at one column, and for joins in a query.

A service consists of all apps that belong to it. So `Dispatch.Api` and `Dispatch.Functions` may both use the tables of
DistributionService.

## Alternatives rejected

- **A database for each service.** The boundary would be impossible to cross by accident, but it is more to run than this system
  needs.
- **One database that every service reads freely.** The least work now. But a change to a table could then break a service that
  nobody thought of, and the services would only look separate.

## Consequences

- One database to run, back up and restore. A backup holds all services at the same moment.
- When the database is down, all services are down.
- A service can still move to its own database later, because nobody else uses its tables.
- Nothing stops a wrong query yet, only this rule and the review. See "Not decided yet" in the [overview](README.md#not-decided-yet).

**Reconsider when** one service needs a different kind of database, or its load slows down the others.
