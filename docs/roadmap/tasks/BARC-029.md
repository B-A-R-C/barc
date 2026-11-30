---
id: BARC-029
title: "barc state: read-only inspection commands"
milestone: M2
priority: medium
status: planned
dependencies: [BARC-022, BARC-018]
optional_dependencies: []
complexity: small
risk: low
---

# BARC-029: barc state: read-only inspection commands

Milestone: [M2 — Domain Core, Persistence and Audit](../roadmap.md#m2)

## Problem statement

Once state is persisted ([BARC-022](BARC-022.md)), maintainers need to inspect what BARC knows — findings, tasks,
histories, runs — without SQL tools and without risk of modifying state.

## Objective

Add read-only `barc state` commands.

## Detailed implementation requirements

1. Commands: `barc state findings list [--category] [--status]`, `barc state findings show <id|fingerprint>`,
   `barc state tasks list [--state]`, `barc state tasks show <task-id>` (incl. transitions, plans, attempts),
   `barc state runs list`, `barc state runs show <run-id>`.
2. All support `--json` using the [BARC-018](BARC-018.md) envelope and `--state <path>` / `BARC_STATE_PATH`.
3. Open the database **read-only** (`Mode=ReadOnly`); fail with exit `3` if missing — never create a database.
4. Pagination: `--limit` (default 50, max 1000) and `--after <id>`.
5. Untrusted text (titles, descriptions) rendered with control characters escaped.

## Relevant components

- `Barc.Cli.Commands.StateCommand`, `Barc.Core.Persistence` query interfaces (read-only `IStateReader`).

## Proposed approach

Add an `IStateReader` port separate from `IStateStore` so read-only commands cannot obtain a writable transaction.

## Expected artifacts

- Commands, reader port + SQLite implementation, CLI tests against a seeded database.

## Acceptance criteria

- [ ] Commands never modify the database (file hash unchanged after running all commands).
- [ ] Missing database → exit 3, no file created.
- [ ] JSON outputs validate against the CLI envelope schema.
- [ ] Terminal escape sequences in stored titles are rendered escaped.

## Required tests

- Seeded-database CLI tests for each command; read-only enforcement test; pagination test.

## Security considerations

State may contain internal details of private repositories; output goes to stdout only, never to remote services.

## Documentation updates

- `docs/reference/cli.md`, `docs/operations/troubleshooting.md`.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-022](BARC-022.md) — State store port and SQLite implementation with schema migrations
  - [BARC-018](BARC-018.md) — CLI output contract: JSON envelope, exit codes and terminal handling
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
