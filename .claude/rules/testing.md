# Testing rules

Who writes tests and when: "Workflow" in `CLAUDE.md`.

## Tooling

- **xUnit**, with plain `Assert` or **AwesomeAssertions** (one style per project). Not FluentAssertions v8+ (commercial licence).
- Fakes are hand-written; no mocking library.
- Unit tests pass on a clean clone with **no network, no Docker and no secrets**.
- Tests that need Docker are tagged `Category=Integration`. When Docker or a container is off they **fail** with a message that says what to start. Never skip them (D-10).

## Style

- Class: `<ClassUnderTest>Tests`. Method: `MethodUnderTest_Scenario_ExpectedBehavior`, e.g. `Parse_EmptyFile_ReturnsNoEntries`. Describe observable behaviour, not internals.
- Arrange-Act-Assert with `// Arrange`, `// Act`, `// Assert` comments. Omit `// Arrange` only when there is nothing to arrange.
- One behaviour per test. Several asserts are fine if they check that one behaviour.
- `[Theory]` for table-driven cases.
- Keep important values visible in the test; hide the rest in builders or helpers.
- Compare lists without depending on order, unless the order matters.

## What to test where

- `tests/DispatchService/Dispatch.UnitTests`: status changes, allocation, the handlers with fakes from `Fakes/`, the workflow with fake activities, and the layers.
- `tests/DispatchService/Dispatch.IntegrationTests`: both real apps in their own processes, with SQL Server, Service Bus and the simulator, including duplicates, timeouts and a crash after sending.

Never put a real secret in a test. New behaviour ships with tests.

**Check that a test of a safety rule can fail:** break the rule, see the test fail, restore it.
