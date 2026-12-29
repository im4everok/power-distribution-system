# System design: demand response dispatch

The full design, with separate services. What is built now is a smaller version, as one app; see
[dispatch-platform-brief.md](dispatch-platform-brief.md). The [roadmap](../README.md#roadmap) leads to this one.
The first sketch is at the [end](#first-sketch).

## Services

```mermaid
flowchart TB
    MO["Market operator"]
    OP["Operator"]

    subgraph CP["ControlPlane service"]
        CPAPI["API: request, change, cancel, view"]
        OUT["OutboxProcessor"]
    end

    BUS{{"Broker (Service Bus)"}}
    DLQ[/"Dead-letter queue"/]

    subgraph DS["DistributionService"]
        SUB["Message handler"]
        QAPI["Read API: status and history"]
        WF["Durable Functions workflow, one per eventId"]
        JOB["Background job: archive old history"]
        ALERT["Alert: over 30 s from request to delivery"]
    end

    subgraph HM["HardwareMap service"]
        HMAPI["Finds the client's system and calls it"]
    end

    subgraph SQL["One SQL Server database; each service uses only its own tables"]
        CPDB[("ControlPlane: requests + outbox")]
        DSDB[("DistributionService: statuses + append-only history")]
        HMDB[("HardwareMap: client to hardware map")]
    end

    HW1["Hardware 1 API"]
    HW2["Hardware 2 API"]
    BLOB[("Blob storage, 7 years")]

    MO -->|"SOAP/XML or REST"| CPAPI
    OP -->|"change, cancel, settle Unknown, view"| CPAPI
    CPAPI -->|"saves data and message together"| CPDB
    CPDB --> OUT
    OUT -->|"ChangeLoad, CancelDispatch, SettleInstruction"| BUS
    BUS --> SUB
    BUS -.->|"can never be processed"| DLQ
    SUB -->|"starts it or sends it an event"| WF
    WF --> DSDB
    WF <-->|"instruction + instructionId out, answer back"| HMAPI
    HMAPI --> HMDB
    HMAPI <--> HW1
    HMAPI <--> HW2
    DSDB -.-> ALERT
    CPAPI -->|"asks for status and history"| QAPI
    QAPI -->|"reads"| DSDB
    DSDB --> JOB --> BLOB
```

**One database, separate services.** The services share one database, because that is less to run and back up. No service reads or
changes the tables of another one: it sends a message or calls the API. So each can change its own tables, and could still move
to its own database later. The price is that they also share an outage of that database.

## Messages

| Message | Fields | Why they are there |
|---|---|---|
| `ChangeLoad` | `eventId`, `version`, `amountMw`, `startTimeUtc`, `endTimeUtc`, `receivedAtUtc` | A `version` that isn't newer than the last one is ignored. `receivedAtUtc` starts the 30-second clock |
| `CancelDispatch` | `eventId`, `reason`, `requestedBy` | Reaches the workflow as an event; the history shows who cancelled and why |
| `SettleInstruction` | `eventId`, `instructionId`, `outcome`, `confirmedMw`, `reason`, `decidedBy` | The operator's decision on an Unknown instruction. `eventId` finds the workflow |
| Instruction to a client | `instructionId`, `amountMw`, `startTimeUtc`, `endTimeUtc` | The same `instructionId` on every resend, so the client acts once |

**Reading goes the other way, without a message.** When the operator opens a dispatch, ControlPlane asks DistributionService for
its status and history, and keeps no copy. If DistributionService doesn't answer in time, ControlPlane says that the status
isn't available right now; it never guesses.

## Workflow

```mermaid
flowchart TD
    A["ChangeLoad received"] --> B["Save the dispatch"]
    B --> C["Choose clients not asked yet,<br/>enough for the missing MW"]
    C --> D["Send to all in parallel,<br/>each with its own instructionId"]
    D --> E["Wait for answers.<br/>No answer: Unknown, resend with the same ID"]
    E --> F{"Target confirmed?"}
    F -->|"yes"| G["Completed"]
    F -->|"no"| H{"Time and clients left?"}
    H -->|"yes"| C
    H -->|"no"| I["PartiallyCompleted, alert the operator"]
    G --> P["Save the result"]
    I --> P

    X["CancelDispatch received,<br/>at any point"] --> Y["Stop sending"]
    Y --> Z["Send a cancellation to every client<br/>that is Sent, Accepted or Unknown"]
    Z --> W["Cancelled"]
    W --> P
```

Unknown counts as 0 MW, but the client gets no other instruction, because it may have acted.

**Example:** 50 MW is needed. Round 1 confirms 35 MW (70%). Round 2 asks another client for the missing 15 MW and gets 10. No
clients are left, so the result is PartiallyCompleted with 45 of 50 MW.

## Statuses of an instruction

```mermaid
stateDiagram-v2
    [*] --> Planned
    Planned --> Sent
    Planned --> Suppressed: operator decides not to send
    Planned --> Cancelled: dispatch cancelled
    Sent --> Accepted: client agrees to all or part
    Sent --> Rejected: client refuses
    Sent --> Unknown: no answer
    Unknown --> Accepted: answer to a resend, or operator decides
    Unknown --> Rejected: answer to a resend, or operator decides
    Sent --> Cancelled: client confirms cancellation
    Accepted --> Cancelled: client confirms cancellation
    Unknown --> Cancelled: client confirms cancellation
```

## What changed from the first sketch

| # | First sketch | Now | Why |
|---|---|---|---|
| 1 | Cancel kills the Durable job | Cancel is an event that the workflow handles | Clients that already have an instruction must be told to stop |
| 2 | Accepted, rejected, suppressed | Unknown added | After a timeout nobody knows whether the client acted |
| 3 | Only `eventId` | An `instructionId` per client | After a crash the instruction is sent again, and the client must act once |
| 4 | `ChangeLoad` without a version | `version` added | An old change that arrives late can't overwrite a newer one |
| 5 | No path for 70% confirmed | The workflow asks other clients, then reports a partial result | The target can be missed without anything having failed |
| 6 | Alert when the calculation takes over 30 seconds | Measured from request to delivery, resends included | That is what the requirement says |

One message was removed: `DistributionChange`. No requirement asks for it and nothing would read it. The history is in the
database, and ControlPlane asks for what it needs to show. Add an event when the first real reader appears, such as billing.

Two open questions in the sketch were also settled:

- **Outbox in HardwareMap?** Not needed. It passes each answer straight to the workflow and publishes nothing itself.
- **Where does the audit data live?** In DistributionService, saved together with the status it describes. A background job
  moves old rows to blob storage.

## First sketch

Redrawn from the Excalidraw data in [task.md](../task.md).

```mermaid
flowchart TB
    CP["ControlPlane service"]
    CPDB[("DB + outbox")]
    OUT["OutboxProcessor"]
    BUS{{"Broker"}}
    DS["DistributionService"]
    DSDB[("DB + inbox / + states?")]
    DF["Durable Functions"]
    HM["HardwareMap service"]
    HMDB[("DB + outbox?")]
    HW1["Hardware 1 API"]
    HW2["Hardware 2 API"]

    CP --- CPDB
    CPDB --- OUT
    OUT -->|"ChangeLoad: eventId, amount, startTime, endTime"| BUS
    BUS -->|"ChangeLoad"| DS
    DS --> DF
    DF --> DSDB
    DF -->|"DistributionChange"| BUS
    DF --> HM
    HM --> HMDB
    HM --> HW1
    HM --> HW2
```
