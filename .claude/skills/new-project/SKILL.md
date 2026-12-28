---
name: new-project
description: >-
  Set up a new project made from this template: agree on what to build, then fill in the blanks in the docs. Use when
  CLAUDE.md still says "not set up".
argument-hint: <your idea in a sentence or two, or a brief>
---

# Set up a new project

The result is a project that the user understands and can explain, with its docs filled in. Setup ends before the first line
of application code.

## 1. Understand the idea

Read what the user gave you. It is material to discuss, even if it says "start with" or lists steps. Then find out what is
still open, a few questions at a time:

- What should it do, and for whom?
- Why build it: to learn something, to show something, or to use it?
- What should work first, and what stays out?
- What is given: technology, budget, accounts, deadline?
- Simple or product-grade? `.claude/rules/quality-level.md` describes both. Recommend one that fits the reason for building it.

Suggest an answer to each question, so that the user can simply agree.

**Done when** you can answer all five from the user's own words or their yes.

## 2. Explain it back

In plain words, on about one screen:

- what the project does, with one example from start to finish;
- its parts, each with what it is for and what would be missing without it;
- each technology, with the problem it solves here and a simpler alternative if there is one;
- the quality level, with what it adds or leaves out in this project;
- the first step: the smallest version that does something useful, and how the user will see that it works.

Explain a technical term where you first use it. Ask what is unclear and what they would change, and repeat until they agree.

**Done when** the user has said that the plan makes sense and is what they want.

## 3. Fill in the blanks

- Replace every `{{...}}` in `CLAUDE.md`, `.claude/rules/` and `docs/`. Write only what was agreed or can be checked. For
  something that doesn't exist yet, such as a build command, write "not yet".
- Set the level in `.claude/rules/quality-level.md`, and record it in `docs/decisions.md`.
- Set the status in `CLAUDE.md` to what exists now: setup done, no code yet, and the agreed first step.
- Replace `README.md`: what the project does, its status, a roadmap from the agreed plan, and "How to run: not yet".
- Record the choices from step 2 that meet the bar in `CLAUDE.md` as rows in `docs/decisions.md`, each with the user's reason.
- Remove what doesn't apply. Without C#, that is the `csharp-guidelines` skill, the C# parts of the rules and `.editorconfig`,
  and the .NET part of `.gitignore`; write the equivalent for the language in use.

**Done when** `grep -rn '{{' --include='*.md' . --exclude-dir=skills` finds nothing, and every path the docs mention exists or
is marked "not yet".

## 4. Hand over

- Delete `.claude/skills/new-project/`, and check that no file still mentions it.
- Show the user the changed files, and the first step again.
- Ask two separate questions: whether to commit the setup, and whether to start on the first step.

**Done when** the user has answered both.
