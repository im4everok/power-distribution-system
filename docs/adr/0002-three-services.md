# 0002. Three services, each with one job

- **Status:** Accepted
- **Date:** 2026-12-29
- **Built so far:** DistributionService. It also does the work of the other two, in a simple form.

## Context

The system has three jobs that change for different reasons. It deals with the people and organisations that ask for something,
it carries out a dispatch without losing or repeating an instruction, and it talks to the systems of many clients, which all
work differently.

## Decision

Each job is a service of its own:

| Service | Job | Never does |
|---|---|---|
| **ControlPlane** | Takes requests, changes, cancellations and decisions, and shows the status. The only one that is open to the outside | Decide how a dispatch goes on |
| **DistributionService** | Carries out the dispatch: who is asked for how much, resending, the statuses and the history | Know how a client's system works |
| **HardwareMap** | Knows which system each client has, and calls it | Resend, or decide what an answer means for the dispatch |

A service never uses another one's code or tables. How they reach each other is in [ADR 0005](0005-messages-and-calls.md).

They are built one at a time: first DistributionService, then ControlPlane, then HardwareMap. Until then:

- `Dispatch.Api` has the endpoints that will move to ControlPlane. It keeps only the one for reading the status.
- The `Companies` folder in `Dispatch.Functions` is what will become HardwareMap.

## Alternatives rejected

- **One app for everything.** Cheaper to build and run, and enough for the current size. But practising with separate services
  is a goal of this project.
- **All three at once.** Nothing would work until everything does. The order above gives a working system after every step.

## Consequences

- A change in how one client's system works stays inside HardwareMap.
- More to run, and more that can fail between the services. Every call and message needs an answer to "what if it doesn't arrive?"
- A request takes an extra step before the first instruction is sent, and that counts for the 30 seconds.
