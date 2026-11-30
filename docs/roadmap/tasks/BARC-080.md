---
id: BARC-080
title: "barc execute: run an authorized plan locally and emit a patch"
milestone: M7
priority: high
status: planned
dependencies: [BARC-067, BARC-074, BARC-076, BARC-079]
optional_dependencies: [BARC-077]
complexity: medium
risk: high
---

# BARC-080: barc execute: run an authorized plan locally and emit a patch

Milestone: [M7 — Secure Execution and Validation](../roadmap.md#m7)

## Problem statement

Execution components (workspace, agent loop, change-set policy, validation, secret scanning) are only useful once
composed into one auditable flow. Before publishing to any platform, maintainers need a safe way to run an
authorized plan locally and inspect the result.

## Objective

Add `barc execute`, which runs one authorized task through the full execution flow on the local machine and emits
a patch file plus a machine-readable result, without pushing, committing to the user's working copy or calling any
platform API.

## Detailed implementation requirements

1. Command: `barc execute --task <task-id> [--output <dir>] [--json]`. Refuses unless the task is in `Authorized`
   state with a valid authorization record ([BARC-067](BARC-067.md)) whose plan hash matches the current plan.
2. Flow: snapshot check (stale ⇒ `Blocked`) → ephemeral workspace ([BARC-072](BARC-072.md)) → sandbox start → agent
   loop ([BARC-074](BARC-074.md)) → change-set extraction and policy ([BARC-075](BARC-075.md)) → secret scan
   ([BARC-079](BARC-079.md)) → validation ([BARC-076](BARC-076.md), with [BARC-077](BARC-077.md) when available) → result.
3. Task transitions: `Authorized → Executing → Validating → Review` on success (here "Review" means "awaiting human
   inspection of the patch"); `Failed` or `Blocked` otherwise, each with reason and attempt record.
4. Outputs in `--output` (default `./.barc-out/<task-id>/`, never inside `.barc/`): `change.patch`
   (`git format-patch`-compatible, binary-safe), `change-set.json`, `validation-result.json`, `transcript.jsonl`
   (redacted), `report.md`.
5. Exit codes per the CLI contract: 0 success, 1 validation failed / policy violation, 3 input unavailable,
   4 not supported (e.g. no sandbox available), 70 internal.
6. `--dry-run` stops after planning checks and prints what would run (no provider calls, no sandbox).
7. Never modifies the user's working tree or git refs.

## Relevant components

- `Barc.Cli` (`ExecuteCommand`), orchestration in `Barc.Core.Execution.TaskExecutor`.
- All M7 components; state store ([BARC-022](BARC-022.md)) for task/attempt persistence.

## Proposed approach

Implement `TaskExecutor` as a small orchestrator with one method per stage, recording each stage in the step
journal so later orchestration ([BARC-090](BARC-090.md)) can reuse and resume it. The CLI command is a thin adapter.

## Expected artifacts

- `TaskExecutor`, `ExecuteCommand`, output writers, `docs/reference/cli.md` entry.

## Acceptance criteria

- [ ] With the scripted fake provider and a fixture repository, `barc execute` produces a patch that applies cleanly with `git apply` to the baseline commit.
- [ ] A non-authorized task is refused with exit code 1 and no provider call.
- [ ] Policy violations and failed validation produce no `change.patch` and exit code 1.
- [ ] The user's working tree and refs are byte-identical before and after (test compares `git status` and refs).
- [ ] All outputs pass secret scanning and validate against their schemas.

## Required tests

- End-to-end CLI tests with the fake provider: success, policy violation, validation failure, stale snapshot,
  budget exhaustion, cancellation (Ctrl+C) with workspace cleanup.

## Security considerations

`barc execute` is the first command that runs untrusted code; it must refuse to run without a sandbox unless the
degraded-mode opt-in of [BARC-071](BARC-071.md) is set, and must state the isolation level in its output.

## Documentation updates

- `docs/reference/cli.md` — `barc execute`.
- `docs/architecture/agent-execution.md` — end-to-end execution sequence diagram.
- `IMPLEMENTATION_STATUS.md` — execution capability status.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-067](BARC-067.md) — Authorization policy engine and human approval records
  - [BARC-074](BARC-074.md) — BARC-owned agent tool loop with workspace-bounded tools
  - [BARC-076](BARC-076.md) — Validation pipeline with machine-readable results
  - [BARC-079](BARC-079.md) — Secret and sensitive-content scanning of change sets and outputs
- **Optional** (useful, not required):
  - [BARC-077](BARC-077.md) — Baseline comparison: no regressions in tests and coverage signals

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
- The `CFG0200` "not implemented" warning for `capabilities.execution` is removed or narrowed accordingly.
