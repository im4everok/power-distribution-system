# Demand Response Dispatch

When the grid is short of power, large users can help by using less. This practice project takes a grid operator's request,
such as "50 MW less between 17:00 and 19:00", sends an instruction to each company taking part, and records how much
reduction was confirmed.

It is built to learn production-style error handling: what to do when a company doesn't answer, a message arrives twice or
the app crashes halfway. All companies, rules and data are invented.

**Status:** setup done, no application code yet.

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

Not yet. It will need the .NET 10 SDK, Docker with at least 4 GB of memory, and Azure Functions Core Tools v4.

## More

- [Design](docs/dispatch-platform-brief.md): the parts, the statuses and what happens when something fails
- [Decisions](docs/decisions.md) and [ADRs](docs/adr/README.md): what was chosen, and why
