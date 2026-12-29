# 0002. Three services, each with one job

- **Status:** Accepted
- **Date:** 2026-12-29
- **Built so far:** DispatchService. It also does the work of the other two, in a simple form.

## Context

The system has three jobs that change for different reasons. It deals with the people and organisations that ask for something,
it carries out a dispatch without losing or repeating an instruction, and it talks to the systems of many companies, which all
work differently.

A **company** is a large power user that is asked to use less. The [original task](../../task.md)
calls it a client, and uses "company" for the owner of this system. Here it is always "company".

## Decision

Each job is a service of its own:

| Service | Job | Never does |
|---|---|---|
| **ControlPlane** | Takes requests, changes, cancellations and decisions, and shows the status. The only one that is open to the outside | Decide how a dispatch goes on |
| **DispatchService** | Knows the companies and how much each can reduce. Carries out the dispatch: who is asked for how much, resending, the statuses and the history | Know how a company's system works |
| **HardwareMap** | Knows which system each company has, and calls it | Resend, or decide what an answer means for the dispatch |

A service never uses another one's code or tables. The only code that they share is the definition of the messages between them.
How they reach each other is in [ADR 0005](0005-messages-and-calls.md).

The company ID is all that DispatchService and HardwareMap have in common. A company and its MW belong to DispatchService, because
only that service knows what a company already promised to other dispatches. The address and the kind of system belong to
HardwareMap.

"Dispatch" is the power sector's word for deciding who delivers or reduces how much, and telling them. "Distribution" means the
local power grid there.

They are built one at a time: first DispatchService, then ControlPlane, then HardwareMap. Until then:

- `Dispatch.Api` has the endpoints that will move to ControlPlane. It keeps only the one for reading the status.
- The `Companies` folder in `Dispatch.Infrastructure` is what will become HardwareMap.

## Alternatives rejected

- **The companies and their MW in HardwareMap.** It would mix a business subject with technical connections. Dividing the MW would
  also need a call to another service, within the 30 seconds.
- **A service of its own for companies,** with contracts and contacts. Likely in a real system, but too much for the few facts
  that are needed here. DispatchService would then keep its own copy, updated by messages.
- **One app for everything.** Cheaper to build and run, and enough for the current size. But practising with separate services
  is a goal of this project.
- **All three at once.** Nothing would work until everything does. The order above gives a working system after every step.

## Consequences

- A change in how one company's system works stays inside HardwareMap.
- More to run, and more that can fail between the services. Every call and message needs an answer to "what if it doesn't arrive?"
- A request takes an extra step before the first instruction is sent, and that counts for the 30 seconds.
