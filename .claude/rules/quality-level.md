# Quality level

**This project: product-grade for failure handling, logging and failure tests; simple for everything else** (D-03)

The user chooses the level, and can choose the other one for a single feature or ticket. Changing it for the project means
changing the line above and its row in `docs/decisions.md`; existing code is only brought up to the new level when the user
asks for it.

## At both levels

Input from outside is validated, secrets stay secret, errors are clear, and new behaviour has tests. The level decides how
much is built around that, never whether the code is correct.

## Simple

For learning, demos and personal tools: the least code that does the job and is easy to explain.

- Build for the normal case and the failures a user will really meet. When something else goes wrong, stop with a clear error.
- Use constants until a value really has to differ between environments.
- Prefer what the framework has built in, and one straightforward way over a flexible one.
- Test the behaviour that was agreed.
- Name a known limit in the README instead of building around it.

## Product-grade

For something that others depend on: it keeps working, and shows what is wrong, when things around it fail. For each feature,
go through this list and tell the user which points apply and what each one costs. Build those they agree to.

- **Failures:** timeouts on every external call, retries for temporary errors only, and no half-finished changes.
- **Load:** limits on input size, concurrency and cost, and paging for lists that can grow.
- **Security:** sign-in and permissions, least privilege, dependency checks.
- **Operations:** structured logs, metrics and tracing, health checks, settings per environment.
- **Data:** migrations, backups, and what happens to old data.
- **Delivery:** a pipeline that builds, tests and deploys, and a way back.
- **Tests:** also failure paths, limits and permissions, and the real external services in E2E tests.
