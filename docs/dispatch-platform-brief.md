# Design: demand response dispatch

What the system does and how it handles failure. The build order is the roadmap in the [README](../README.md); the reasons
are in [decisions.md](decisions.md) and the [ADRs](adr/README.md). Built so far: flow steps 1, 2, 3
and 5, over HTTP, with one company, resends and a decision by the operator.
The full version, with separate services, is in [system-design.md](system-design.md).

## Example

The grid operator asks for 50 MW less. The companies are consumers, so "20 MW" means using 20 MW less than normal.

1. Round 1 asks A for 20, B for 15 and C for 15. A and B accept and C refuses: 35 MW is confirmed.
2. Round 2 asks D for the missing 15. D accepts 10: 45 MW is confirmed.
3. No companies are left. The dispatch ends as PartiallyCompleted with 45 of 50 MW, and the operator is alerted.

## Parts

| Part | Job |
|---|---|
| `Dispatch.Api` | Receives requests and decisions, starts the workflow or sends it an event, and returns the status. Only reads the database |
| `Dispatch.Functions` | Runs one workflow per request, which saves the dispatch and contacts the companies. Receives the messages |
| `Dispatch.Application` | What those two share: for each use case its input, its checks and its handlers |
| `Dispatch.Infrastructure` | The connections to the database, the workflow engine and the companies |
| `Dispatch.Domain` | Statuses and their allowed changes, and who is asked for how much. Plain C# |
| `CompanySimulator` | Plays the companies: accepts, accepts part, refuses, fails or stays silent, always or a few times |
| SQL Server | Dispatches, instructions and an append-only history |
| Service Bus emulator | Delivers requests as messages |
| Durable Task Scheduler emulator, Azurite | Workflow progress, and the storage that Functions needs |

## Request

`eventId`, `amountMw`, `startTimeUtc`, `endTimeUtc`. A `version` is added when a running dispatch can be changed.

## Statuses

- **Dispatch:** Requested, InProgress, Completed, PartiallyCompleted, Failed, Cancelled.
- **Instruction:** Planned, Sent, Accepted, Rejected, Unknown, Cancelled. Suppressed comes later.

**Unknown** means that the company didn't answer, so it may or may not have acted. It is not a refusal.
Each history entry records the old and new status, when, who or what changed it, and why.

## Flow

1. Validate the request and start the workflow, with `eventId` as its ID.
2. Save the dispatch, as the first step of the workflow.
3. Choose companies (D-17) and send each its own instruction, with an `instructionId` that stays the same when it is resent.
4. While reduction is missing, time is left and there are companies not asked yet, repeat step 3 for the missing amount.
5. Save the result.

The goal is that an instruction arrives within 30 seconds of the request, retries included.

## When something fails

| What goes wrong | What happens |
|---|---|
| Invalid request | A clear 400 error; nothing is saved or started |
| The same request twice | The second one gets a 409 and changes nothing |
| The app that runs the workflows is down | The API still accepts requests and shows them as Received. The workflows continue once the app runs |
| The app stops after accepting a request | The workflow continues after a restart and saves the dispatch |
| The database is down | Saving is tried 5 times, in 15 to 40 seconds. After that the status is `NotSaved` |
| The workflow engine is down or hangs | The caller gets an error within 10 seconds, and can safely send the request again |
| A company refuses | A normal result, not an exception |
| A company gives an answer that makes no sense, such as more MW than asked | Unknown, with the reason in the history and a warning in the log. It may have acted. Not sent again: the same instruction would get the same answer |
| The database is down when a company has answered | Saving is tried for about an hour, because the answer must not get lost |
| A company is silent, can't be reached or fails temporarily (HTTP 408, 429 or 5xx) | Unknown, then the same instruction up to 3 more times, after 1, 2 and 4 seconds. Each try waits 5 seconds for an answer |
| A company answers with another HTTP error | Unknown, and not sent again: the instruction itself is the problem |
| Retries run out | It stays Unknown and counts as 0 MW, the dispatch stays InProgress, and a warning says that it needs a person. The company gets no other instruction, and the workflow waits for the operator's decision, however long that takes and also after a restart |
| The operator sends a decision twice | It counts once. After it is saved, another one gets a 409 |
| The company answers after the operator decided, but before the tries ran out | The answer of the company counts, and the decision is ignored |
| The operator settles an instruction that isn't Unknown, or whose workflow has stopped | A 409 that says why; nothing changes |
| A step is running twice at the same time | Only one of them can save; the other one tries again and finds that it is done |
| A crash after sending, before saving | The step runs again with the same `instructionId`, and the company acts once |
| Cancelled while sending | Sending stops. Every company that is Sent, Accepted or Unknown gets a cancellation |
| Too little is confirmed | Other companies are asked, then the result is PartiallyCompleted |
| The same message arrives twice, or after the same request over HTTP | The second one changes nothing and leaves the queue |
| The app stops before it has finished with a message | The message is delivered again. If its workflow was started already, that counts as a repeat |
| Service Bus is down | Requests over HTTP and running workflows go on. New messages have to wait with the sender |
| A message can never be processed: it can't be read, or the request is invalid | It goes to the dead-letter queue at the first try, with the reason, for a person to look at. The messages behind it go on |
| The workflow engine is down when a message arrives | It is tried again every 2 seconds. After 30 seconds an error says that the event is late, because an instruction should have arrived by then. After ten deliveries of 30 seconds, about five minutes, it goes to the dead-letter queue |
| An unexpected bug | Logged in full; the caller gets a generic error |
