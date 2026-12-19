# Code Quality and Contributor Standards

This document defines how we want ChocolateCake code to look, read, log, and evolve. It applies to human contributors and automated coding tools, including LLM-based agents. The goal is code that another person or agent can understand, debug, test, and safely extend without needing the original author's memory.

These are standards for **new and modified code**. Improve existing code incrementally when touching it; do not create enormous formatting-only diffs unless a dedicated cleanup is approved.

## 1. Core principles

1. **Understand before editing.** Trace the call path, data format, lifecycle and platform boundary before changing behavior.
2. **Keep changes focused.** Prefer small, reviewable commits that do one job.
3. **Make behavior observable.** Log meaningful state transitions and failures with stable tags and useful context.
4. **Explain the non-obvious.** Comments should preserve reasoning, assumptions, constraints and compatibility details.
5. **Preserve compatibility.** Do not casually change serialized IDs, file layouts, save formats, public method signatures, title IDs or native ABI boundaries.
6. **Prove what you claim.** Run relevant tests and state clearly whether validation was on host, Vita3K or physical hardware.
7. **Make hand-offs complete.** Document what changed, why, how to test it, and what remains uncertain.

## 2. Formatting, spacing and organization

- Follow the established style of the file and language. Do not mix formatting styles in one file.
- Use consistent indentation; never use tabs and spaces interchangeably.
- Keep one logical statement per line where practical. Avoid dense, compressed code and unnecessary one-line control flow.
- Put blank lines between logical sections: setup, validation, main work, cleanup and return.
- Keep functions focused. Extract a helper when it gives a meaningful name to a repeated or complex operation.
- Use descriptive names. Avoid unexplained abbreviations, single-letter names outside short conventional loops, and ambiguous names such as `data`, `thing` or `temp` when a more specific name is available.
- Group related declarations and helpers together. Keep platform-specific code at clear platform boundaries.
- Keep lines reasonably readable; wrap long expressions and argument lists rather than allowing horizontal sprawl.
- Do not reformat unrelated code in a functional bug-fix commit.
- Preserve existing file encodings and line endings unless a deliberate conversion is part of the change.

### File layout

Where appropriate, organize source files in this order:

1. File header / license notice already required by the project.
2. Imports, includes and declarations.
3. Constants and types.
4. Public entry points.
5. Private helpers grouped by responsibility.
6. Cleanup or platform-specific implementation sections.

Do not add empty section headers or boilerplate that makes a small file harder to read.

## 3. Comments and documentation

Comments should answer **why**, **what must remain true**, or **what is surprising**. The code itself should show the obvious steps.

Good comments explain:
- Why a compatibility workaround exists.
- Which original game behavior, assembly method, serialized field or native API is being matched.
- Ownership, lifetime, threading or ordering requirements.
- Units, coordinate spaces, alpha conventions, alignment or binary layout.
- Hardware limitations and known approximations.
- Why an apparently redundant operation must remain.

Avoid:
- Comments that merely translate the next line into English.
- Stale comments that disagree with the code.
- Large commented-out code blocks.
- Vague notes such as `// fix this` or `// magic`.

Use a tracked issue or a precise TODO when follow-up work is real:

```c
// TODO(#123): Replace this fallback after the Vita audio path supports sample-accurate seeking.
```

If there is no issue number, describe the missing condition rather than inventing one:

```csharp
// TODO: Add a hardware regression test when a physical Vita test device is available.
```

For public or non-obvious APIs, document inputs, outputs, ownership and failure behavior using the language's normal documentation style. Update comments whenever behavior changes.

## 4. Logging and color

Use the shared tags and levels in [DEBUGGING.md](DEBUGGING.md). New logs should follow:

```text
[LEVEL][#TAG] Short description key=value
```

Example:

```text
[INFO][#BOOT] Managed runtime ready assemblies=42
[WARN][#DATA] Optional file not found path=...
[ERROR][#MONO] Assembly load failed name=...
[DEBUG][#INPUT] Button state changed button=CROSS pressed=true
[PERF][#RENDER] Frame completed elapsed_us=...
```

### Terminal colors

When the logger supports ANSI colors, use this mapping:

| Level | Color | Meaning |
| --- | --- | --- |
| `ERROR` | Red | Operation failed or cannot safely continue |
| `WARN` | Yellow | Unexpected condition; execution may continue |
| `INFO` | Cyan | Useful lifecycle or progress milestone |
| `DEBUG` | Gray | Detailed diagnostic information |
| `PERF` | Magenta | Timing and resource measurements |

Color requirements:
- Always retain the textual level and hashtag, even when color is enabled.
- Enable ANSI colors only when output is a compatible interactive terminal, or when explicitly requested.
- Disable color for redirected logs, machine-readable output and test snapshots unless the consumer explicitly supports ANSI.
- Reset terminal color after every colored segment so later output is not unintentionally tinted.
- Never make color the only indicator of severity.
- Do not add ANSI escape sequences directly to source comments or committed log examples.

Do not introduce a new logging framework just to add colors. Extend the existing logger consistently and test both colored terminal output and plain-text output.

### Source syntax colors

Source code should remain ordinary, correctly formatted C, C#, Python, shell or other project language. Let editors and GitHub provide syntax highlighting. Do not insert color codes or decorative color markers into source code.

## 5. Error handling and diagnostics

- Check return values from native APIs and system calls when failure is possible.
- Include the operation, relevant identifier/path and error code in failure logs where safe.
- Do not silently swallow exceptions or errors. If a failure is intentionally recoverable, explain the fallback.
- Avoid logging secrets, tokens, personal data, signed URLs or proprietary game content.
- Prefer one useful error at the point of failure over repeated vague messages at every caller.
- Preserve the first failure context when propagating errors.
- Do not use logs as a substitute for tests.

## 6. Tests and change verification

For every behavior change:

1. Identify the expected behavior and the smallest relevant test.
2. Add or update a regression test when practical.
3. Run the focused test first.
4. Run related tests after the focused test passes.
5. Record the exact commands and results.
6. Label the environment: host/Linux, Vita3K or physical PS Vita.
7. State any tests that could not be run and why.

Never report a test as passed if it was not run. A host or emulator pass is not proof of physical Vita compatibility.

## 7. Rules for coding agents and LLMs

Any automated agent working in this repository must:

- Read [AGENTS.md](AGENTS.md), this document, and the relevant subsystem documentation before editing.
- Inspect the actual source and current branch state; do not assume that a previous summary describes the current code.
- Follow existing project patterns unless there is a documented reason to change them.
- Search for callers, implementations, tests, serialized references and related native/managed boundaries before changing an API.
- Never invent game methods, assembly names, file formats, tool versions, test results or hardware results.
- Mark assumptions explicitly and ask when a missing fact could change the implementation.
- Keep proprietary game files, credentials, saves and private data out of commits and logs.
- Avoid broad mechanical rewrites, mass renames or formatting churn without a scoped plan and review.
- Update relevant documentation and tests in the same change.
- Provide a hand-off summary containing: files changed, behavior changed, tests run, tests not run, risks and next steps.

### Suggested change summary

```text
Summary:
- ...

Why:
- ...

Files:
- ...

Validation:
- PASS: command / environment
- NOT RUN: reason

Risks / follow-up:
- ...
```

## 8. Review checklist

Before committing, check:

- [ ] Names and layout make the code easy to scan.
- [ ] Indentation and blank lines are consistent with the file.
- [ ] Comments explain reasoning and remain accurate.
- [ ] Logs use the standard level and hashtag format.
- [ ] Terminal colors preserve plain-text readability.
- [ ] Errors include actionable context without leaking private data.
- [ ] Tests cover the changed behavior where practical.
- [ ] No unrelated formatting or generated files were included.
- [ ] Documentation and agent instructions are up to date.
- [ ] The commit message describes the actual change.
