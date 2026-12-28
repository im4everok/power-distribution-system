# Pet project template

A starting point for my pet projects, with Claude Code already set up. It contains no application code.

## Start a project

1. Select **Use this template** on GitHub, then clone the new repository. Without GitHub, copy this folder instead.
2. Open it in Claude Code and run `/new-project`, with your idea in a sentence or two.

Claude asks what you want to build, explains the plan in plain words and fills in the blanks once you agree. It writes no
application code during setup, and it replaces this README with one for your project.

## What's inside

| Path | Purpose |
|---|---|
| `CLAUDE.md` | What Claude reads in every session: the project, commands, workflow |
| `.claude/rules/` | Rules for architecture, code and tests, and the quality level: simple or product-grade |
| `.claude/skills/new-project/` | The setup steps; removed when setup is finished |
| `.claude/skills/csharp-guidelines/` | Dennis Doomen's C# guidelines, under their own [licence](.claude/skills/csharp-guidelines/NOTICE.md) |
| `.claude/settings.json` | Asks before every commit and push, blocks reading `.env` files, adds no attribution lines |
| `.mcp.json` | GitHub's MCP server; needs a token in the `GITHUB_MCP_PAT` environment variable |
| `docs/` | Decisions, ADRs and settings for agent skills |
| `.editorconfig`, `.gitignore`, `.gitattributes` | Code style and Git settings, mainly for .NET |

`{{Double braces}}` mark the blanks that `/new-project` fills in.

## Change the template

Projects are copies, so a change here only reaches new ones. If a rule proves useful in a project, copy it back without
the project's details.
