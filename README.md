# Demand Response Dispatch

When the grid is short of power, large users can help by using less. This practice project takes a grid operator's request,
such as "50 MW less between 17:00 and 19:00", sends an instruction to each company taking part, and records how much
reduction was confirmed.

It is built to learn production-style error handling: what to do when a company doesn't answer, a message arrives twice or
the app crashes halfway. All companies, rules and data are invented.

**Status:** a request over HTTP or in a message becomes a saved dispatch, one simulated company gets an instruction, and its answer decides how
the dispatch ends. A company that doesn't answer gets the same instruction again, up to four times. When the app
crashes before an answer is saved, it continues after a restart, and the company still reduces only once. When there is
still no answer, the dispatch waits for a person, who settles it by hand.

## Parts

| Part | Job |
|---|---|
| `Dispatch.Api` | Receives requests and the operator's decisions, and returns the status. Never changes a dispatch itself |
| `Dispatch.Functions` | Runs the workflows: saves, sends to the company, waits. Also takes requests from the queue `change-load`. Has no endpoints |
| `CompanySimulator` | Plays the company |

The first two are one service, DispatchService, that shares a database. Its code is in `src/DispatchService/`; every service gets
a folder like that. The messages between services are in `src/Contracts/`. When `Dispatch.Functions` is down, the API still accepts requests, and
they are handled once it runs again.

## Roadmap

1. **One request, one company.** An HTTP request starts a workflow that sends one instruction. The company simulator stays
   silent once. The history then shows `Sent → Unknown → Accepted`, and the company has reduced only once.
2. **Messages and crashes.** Requests also arrive through Service Bus. Tests cover failure, retry and replay: a duplicate, a
   crash after sending but before saving, and a message that can never be processed. An operator can settle an Unknown
   instruction by hand. *All built.*
3. **ControlPlane as its own service.** It takes the requests and the operator's actions, saves each one together with its
   message (an outbox), and sends it over Service Bus. `Dispatch.Api` and `Dispatch.Functions` stay behind it, as the
   DispatchService.
4. **HardwareMap as its own service, and several companies.** It knows how to reach each company. Other companies cover a
   shortfall, a dispatch can end partially completed, and the operator can cancel while instructions are still being sent.

From step 3 on, the services share one SQL Server database, but each uses only its own tables. They reach each other only
through messages and APIs, as in the [full design](docs/system-design.md).

Later: suppression (deliberately not sending an instruction), changing a running dispatch, and releasing single companies
when too much reduction was confirmed.

## Known limits

- "Accepted" means that a company agreed to reduce. Nothing checks a meter to see whether it did.
- A surplus is recorded and shown to the operator, but not corrected automatically.
- An instruction is sent four times at most. If there is still no usable answer, it stays `Unknown` and its dispatch
  `InProgress` until a person settles it. The log says "needs a person" once; there is no reminder and no deadline.
- There is no sign-in, so nobody checks the name of the operator who settles an instruction.
- The answer to a decision only says that it was received. When the company answers first, or another decision arrives first, that
  one counts. A settled instruction can't be corrected.
- Resending is only safe with a company that recognises an `instructionId` that it already has.
- The history shows `Unknown` once, with the reason of the first try. The log has the reason of every try.
- All four tries start within 30 seconds of the request. That can take longer when saving fails in between, because the next
  try waits until `Unknown` is saved.
- When the database is down for longer than 15 to 40 seconds, saving is given up: the status becomes `NotSaved`, nothing is sent
  to a company, and the operator has to send the request again with a new `eventId`.
- When the database fails right after that, the dispatch can stay `Requested`, also with nothing sent. The log says so. Once a
  company has answered, saving the answer is tried for about an hour.
- A message with an `eventId` that was used before changes nothing, also when its amount differs. Only the log says so.
- When the workflow engine is down, a message is tried every few seconds for about five minutes. After that it goes to the
  dead-letter queue, and somebody has to send the request again.
- An instruction has to arrive within 30 seconds of the request, but trying to start the workflow and trying to reach the company
  share that time. After trouble with both, the last tries come too late.
- An error in the log is the only sign that a request is late or that a message was put aside. Nobody is alerted. A request over HTTP
  isn't checked for being late.
- A message waits in the queue for one hour at most, the longest that the emulator allows. After that Service Bus moves it to the
  dead-letter queue too, and the log doesn't mention that. The emulator loses all its messages when it restarts.
- Everything runs locally on emulators. There is no sign-in, UI, SOAP input, payment, long-term archive or Azure deployment.

## How to run

You need the .NET 10 SDK, Docker with at least 4 GB of memory, and Azure Functions Core Tools v4.

```powershell
./start.ps1                    # SQL Server, the emulators and the tables; waits until they are ready
```

Then start these three, each in its own window:

```powershell
dotnet run --project src/DispatchService/Dispatch.Api     # the API, on http://localhost:7070
cd src/DispatchService/Dispatch.Functions; func start     # runs the workflows, on port 7071; nobody has to call it
dotnet run --project src/CompanySimulator                 # the company, on http://localhost:7080; forgets everything when it stops
```

The first run of `start.ps1` creates `deploy/.env`, and in `src/DispatchService/` the files
`Dispatch.Functions/local.settings.json` and `Dispatch.Api/appsettings.Development.json`, with a random database password. All
are git-ignored; the example files next to them show what they contain. After an update, run `./start.ps1` again: it adds new tables
and settings. Then try, in another window:

```powershell
Invoke-RestMethod http://localhost:7070/api/health                  # is the database reachable?

$request = '{ "eventId": "evt-1", "amountMw": 50, "startTimeUtc": "2027-01-15T17:00:00Z", "endTimeUtc": "2027-01-15T19:00:00Z" }'
Invoke-RestMethod http://localhost:7070/api/dispatches -Method Post -ContentType application/json -Body $request
Invoke-RestMethod http://localhost:7070/api/dispatches/evt-1 | ConvertTo-Json -Depth 5   # the status, the answer and the history

Invoke-RestMethod http://localhost:7080/instructions | ConvertTo-Json   # what the company received, and really reduced
Invoke-RestMethod http://localhost:7080/behaviour/Refuse -Method Put     # what it does from now on
Invoke-RestMethod 'http://localhost:7080/behaviour/StaySilent?times=1' -Method Put     # only once; after that it accepts
```

| Answer to `POST` | Meaning | What to do |
|---|---|---|
| 202 | Received; the work continues in the background | Read the status |
| 400 | Something in the request is wrong, and the answer names it | Correct it and send it again |
| 409 | This `eventId` was already received, so nothing changed | Read the status |
| 500, or no answer | It may or may not have been received | Send it again with the **same** `eventId` |

| Behaviour of the company | Instruction | Dispatch |
|---|---|---|
| `Accept` (at the start) | `Accepted` | `Completed` |
| `AcceptPart`: half of the amount | `Accepted` | `PartiallyCompleted` |
| `Refuse` | `Rejected` | `Failed` |
| `AcceptTooMuch`: claims more than was asked | `Unknown`, and not sent again | Stays `InProgress` until you settle it |
| `Fail` (HTTP 503), `StaySilent`, or `ReduceSilently`: reduces, but doesn't answer | `Unknown`, and sent again after 1, 2 and 4 seconds | `Completed` once an answer comes, otherwise stays `InProgress` until you settle it |

Use a new `eventId` for every try. The status is `Received` until the dispatch is saved, and `Requested` until the instruction is
sent. Capitals make no difference in an `eventId`.
<http://localhost:8082> shows the workflows.

### Send a request as a message

This is how another service will send its requests. The message waits until `Dispatch.Functions` runs:

```powershell
dotnet run tools/SendChangeLoad.cs msg-1 50     # eventId and MW, from the root folder
Invoke-RestMethod http://localhost:7070/api/dispatches/msg-1 | ConvertTo-Json -Depth 5
```

A message gets no answer. Read the dispatch to see what became of it: 404 means that it wasn't handled yet, or that it was
refused. The log of `Dispatch.Functions` has the reason. Send the same message again, or the same `eventId` over HTTP, and nothing
changes.

### See the messages that were put aside

A message that can't be processed goes to the dead-letter queue. That is a separate part of the queue, where messages wait for a
person and don't hold up the others:

```powershell
dotnet run tools/SendChangeLoad.cs broken-1 -5     # less than 0 MW can never work
dotnet run tools/ShowDeadLetters.cs                # the reason and the content; takes nothing out of the queue
```

| Reason | What happened | What to do |
|---|---|---|
| `UnreadableMessage` | It isn't valid JSON, or a value has the wrong type. Not tried again | Let the sender correct it |
| `InvalidRequest` | A field is missing or wrong; the details name it. Not tried again | Let the sender correct it |
| `MaxDeliveryCountExceeded` | It failed for about five minutes, in ten deliveries, for example because the workflow engine was down | Solve that, and send the request again with the same `eventId` |
| `TTLExpiredException` | It waited for more than an hour | Send the request again, if it still matters |

The log has an error for each of the first three, with the `eventId` if that could be read, but never with the content. It also has
an error, "is late", when a message still fails after 30 seconds, or when its workflow starts later than that. A try that will
be repeated is only a warning. The Functions host adds its own lines about every failed delivery.

### Settle an instruction by hand

When a company gave no usable answer, phone it and record what it did. The dispatch then ends with that outcome:

```powershell
Invoke-RestMethod http://localhost:7080/behaviour/AcceptTooMuch -Method Put     # Unknown at once; StaySilent takes 27 seconds
$request = '{ "eventId": "settle-1", "amountMw": 50, "startTimeUtc": "2027-01-15T17:00:00Z", "endTimeUtc": "2027-01-15T19:00:00Z" }'
Invoke-RestMethod http://localhost:7070/api/dispatches -Method Post -ContentType application/json -Body $request
do { Start-Sleep -Milliseconds 200; $dispatch = Invoke-RestMethod http://localhost:7070/api/dispatches/settle-1 } until ($dispatch.instructions.status -eq 'Unknown')
$id = $dispatch.instructions[0].instructionId

$decision = '{ "outcome": "Accepted", "confirmedMw": 30, "decidedBy": "Kim", "reason": "Confirmed by phone" }'
Invoke-RestMethod "http://localhost:7070/api/dispatches/settle-1/instructions/$id/decision" -Method Post -ContentType application/json -Body $decision
Start-Sleep -Seconds 1
Invoke-RestMethod http://localhost:7070/api/dispatches/settle-1 | ConvertTo-Json -Depth 5   # PartiallyCompleted, by Operator Kim
```

`outcome` is `Accepted` with a `confirmedMw`, or `Rejected` without one. A name and a reason are always required.

| Answer | Meaning |
|---|---|
| 202 | Received; read the dispatch to see the outcome |
| 400 | Something in the decision is wrong, and the answer names it |
| 404 | No dispatch with this `eventId` has this instruction |
| 409 | Nothing changed: the instruction isn't `Unknown`, or the workflow of its dispatch has stopped |

### Show a crash by hand

The app that runs the workflows is killed after the company has reduced, but before its answer is saved. Restart the simulator first, so that it starts
at 0 MW. Then run this in another window; a silent company leaves 5 seconds for the kill:

```powershell
Invoke-RestMethod 'http://localhost:7080/behaviour/ReduceSilently?times=1' -Method Put
$request = '{ "eventId": "crash-1", "amountMw": 50, "startTimeUtc": "2027-01-15T17:00:00Z", "endTimeUtc": "2027-01-15T19:00:00Z" }'
Invoke-RestMethod http://localhost:7070/api/dispatches -Method Post -ContentType application/json -Body $request
do { Start-Sleep -Milliseconds 200 } until ((Invoke-RestMethod http://localhost:7080/instructions).reducedMw -eq 50)
taskkill /F /T /PID (Get-NetTCPConnection -LocalPort 7071 -State Listen | Select-Object -First 1).OwningProcess
```

Run `func start` again, and a few seconds later:

```powershell
Invoke-RestMethod http://localhost:7070/api/dispatches/crash-1 | ConvertTo-Json -Depth 5   # Completed: Sent, then Accepted
Invoke-RestMethod http://localhost:7080/instructions | ConvertTo-Json   # received twice with one instructionId, reduced 50 MW once
```

The containers have to keep running: the workflow emulator remembers in memory how far each dispatch is.

| Task | Command, from the root folder |
|---|---|
| Unit tests, without Docker | `dotnet test --project tests/DispatchService/Dispatch.UnitTests` |
| Integration tests, after `./start.ps1` | `dotnet test --project tests/DispatchService/Dispatch.IntegrationTests` |
| Stop the containers, keep the database | `docker compose -f deploy/docker-compose.yml stop` |
| Remove the containers and the database | `docker compose -f deploy/docker-compose.yml down` |

When a required setting is missing, the app names it and stops. The Functions host usually stops within seconds, but
sometimes takes up to a minute.

Measured during the integration tests, the containers used about 1.4 GB: SQL Server 1 GB, the Service Bus emulator 155 MB, the
workflow emulator 135 MB and Azurite 80 MB. SQL Server is limited to 2 GB, so about 1.5 GB of Docker's memory stays free.

## More

- [Design](docs/dispatch-platform-brief.md): the parts, the statuses and what happens when something fails
- [Decisions](docs/decisions.md) and [ADRs](docs/adr/README.md): what was chosen, and why
