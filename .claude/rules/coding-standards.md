# Coding standards

Apply the **`csharp-guidelines`** skill (Dennis Doomen's C# guidelines) whenever you write, review or refactor C#. Everything in it applies, except the points below.

## Exceptions, for test code only

- **AV1602:** test classes end in `Tests`, not `Specs`.
- **AV1600, AV1702:** test methods are named `MethodUnderTest_Scenario_ExpectedBehavior`, each part in PascalCase. Production identifiers have no underscores.
- **AV2310, AV2316:** test methods carry `// Arrange`, `// Act`, `// Assert` comments.
- **AV2305:** test classes and methods need no XML docs; shared test helpers do.

## Project conventions

- Treat nullable warnings as real issues; don't silence them with `!` without a reason.
- I/O is async all the way. Every async method takes a `CancellationToken` and passes it on, except workflow methods (see `workflows.md`). Never block on a task with `.Result` or `.Wait()`.
- No `Async` suffix unless a sync version also exists (AV1755): `FindOrders`, not `FindOrdersAsync`.
- Log with `ILogger` message templates, not string interpolation.
- Package versions only in `Directory.Packages.props`; target framework and compiler settings only in `Directory.Build.props`; SDK version only in `global.json`; style in `.editorconfig`. Never in a `.csproj`.
