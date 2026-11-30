---
id: BARC-047
title: "barc budget status and budget section in run reports"
milestone: M4
priority: medium
status: planned
dependencies: [BARC-044, BARC-027]
optional_dependencies: []
complexity: small
risk: low
---

# BARC-047: barc budget status and budget section in run reports

Milestone: [M4 — Budget and Cost Accounting](../roadmap.md#m4)

## Problem statement

Operators and maintainers need to see what has been spent, what is reserved and what remains, per scope — and
need to trust that these numbers are labelled honestly (estimated vs. reported vs. billed).

## Objective

Add `barc budget status` and a budget section in run reports, reading from the ledger without modifying it.

## Detailed implementation requirements

1. `barc budget status [--json] [--period day|month] [--provider <id>]` prints per scope: limit, committed
   (reported), reserved (active), expired-unreconciled, available, overrun flag, and the price table version
   used for estimates.
2. JSON output follows the CLI envelope from [BARC-018](BARC-018.md) with `schema_version`.
3. The run report ([BARC-027](BARC-027.md)) gains a `budget` section: per-call estimated vs. reported cost,
   reservation denials with scope and reason, totals per cost kind.
4. Every figure is labelled with its `CostKind`; billed figures appear only if a billing integration supplied
   them (none exists yet — the column shows "not available").
5. Exit code `3` if the state store is unavailable; the command never creates a store.

## Relevant components

- `src/Barc.Cli/Commands/BudgetCommand.cs`.
- `src/Barc.Core/Reporting/` budget report fragment.

## Proposed approach

Read-only queries over the ledger; rendering via the shared report renderer (Markdown + JSON).

## Expected artifacts

- Command, report fragment, JSON schema update for run reports, CLI reference entry.

## Acceptance criteria

- [ ] Output for a seeded ledger matches a golden file (text and JSON).
- [ ] Missing store → exit code 3 and no file created.
- [ ] No output contains "balance" or "remaining credit" claims.
- [ ] Every monetary value in JSON carries `kind` and `currency`.

## Required tests

- Golden-file tests for text and JSON; empty ledger; overrun scope; expired reservations.

## Security considerations

Read-only; must not print provider credentials or request payloads. Running it must not require provider credentials.

## Documentation updates

- `docs/reference/cli.md` — `barc budget status`.
- `docs/architecture/observability.md` — budget section of run reports.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-044](BARC-044.md) — Hierarchical budget scopes and period accounting
  - [BARC-027](BARC-027.md) — Run report model, JSON schema and Markdown rendering
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.

