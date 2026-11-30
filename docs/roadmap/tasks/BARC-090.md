---
id: BARC-090
title: "Run orchestrator: end-to-end pipeline with checkpoints and resume"
milestone: M9
priority: critical
status: planned
dependencies: [BARC-025, BARC-069, BARC-080, BARC-084]
optional_dependencies: [BARC-086]
complexity: large
risk: high
---

# BARC-090: Run orchestrator: end-to-end pipeline with checkpoints and resume

Milestone: [M9 — Autonomous Operation and Budget-Aware Scheduling](../roadmap.md#m9)

## Problem statement

By the end of M8 every pipeline stage exists as a separately invocable command (`barc analyze`, `barc discover`,
`barc plan`, `barc execute`, publishing). Nothing yet chains them into one run that survives crashes, CI job
timeouts or cancellation without repeating paid provider calls, re-executing authorized work twice or publishing
duplicate pull requests.

## Objective

Provide a run orchestrator that executes the full pipeline (snapshot → analyze → intake → evaluate → classify →
prioritize → plan → authorize → execute → validate → scan → publish → reconcile) as a sequence of journaled steps,
and that resumes an interrupted run from its last committed checkpoint with exactly-once side effects.

## Detailed implementation requirements

1. Define `RunPlan` as an ordered list of `RunStep` descriptors (stable step ids, e.g. `snapshot`, `analyze`,
   `intake`, `plan:<task-id>`, `execute:<task-id>`, `publish:<task-id>`), derived deterministically from the run
   type (see [BARC-091](BARC-091.md)) and the effective policy.
2. Each step declares its side-effect class: `pure` (re-runnable), `paid` (provider calls; guarded by ledger
   reservations), `external` (platform writes; guarded by idempotency keys from [BARC-024](BARC-024.md)).
3. Before executing a step, write a `started` journal entry ([BARC-025](BARC-025.md)); after success write
   `completed` with the step's output reference (content hash of persisted results). Failures write `failed`
   with a classified error (`transient`, `policy`, `budget`, `validation`, `internal`).
4. Resume semantics: on `barc run --resume <run-id>` (or automatic resume of the latest incomplete run for the same
   trigger idempotency key), skip `completed` steps, re-run `pure` steps that were `started` but not completed,
   and for `paid`/`external` steps first reconcile: query the ledger/platform by idempotency key and adopt the
   existing result instead of repeating the action.
5. Before resuming any step after `analyze`, re-check repository snapshot staleness ([BARC-026](BARC-026.md)); if the
   default branch moved, mark affected tasks `Blocked` (reason `stale-snapshot`) and stop the run cleanly.
6. Enforce run-level limits from the execution governor ([BARC-046](BARC-046.md)): run timeout, per-task timeout and
   concurrency; on run timeout, finish the current step's journal entry and exit with a resumable status.
7. Cancellation (SIGINT/SIGTERM, CI cancel) propagates a `CancellationToken`; the orchestrator releases budget
   reservations of uncommitted calls and records `cancelled` in the journal.
8. Every task state change goes through `EngineeringTask.TransitionTo` with actor `System:barc-orchestrator`;
   authorization is never performed by the orchestrator itself, only requested from the policy engine
   ([BARC-067](BARC-067.md)).
9. Produce a run report ([BARC-027](BARC-027.md)) on every exit path, including failure and cancellation.
10. CLI: `barc run [--type discovery|maintenance|reactive] [--resume <run-id>] [--dry-run] [--json]`; `--dry-run`
    stops before `execute` and never calls `paid` steps beyond analysis budgets explicitly allowed.

## Relevant components

- `Barc.Core.Orchestration` (new namespace): `RunOrchestrator`, `RunPlan`, `RunStep`, `StepOutcome`.
- `Barc.Core` ports: state store, step journal, ledger, source control platform, policy engine.
- `Barc.Cli/Commands/RunCommand.cs` (new).
- `Barc.Persistence.Sqlite` (journal tables from BARC-025).

## Proposed approach

Implement the orchestrator as a plain loop over a deterministic step list rather than a generic workflow engine
(ADR-0010 rejects a workflow dependency). Keep each stage behind its existing service interface so the
orchestrator contains only sequencing, journaling, reconciliation and limit enforcement. Use the scripted fake
provider ([BARC-050](BARC-050.md)) and an in-memory platform fake for end-to-end tests; inject a "crash after
step N" hook in tests to verify resume.

## Expected artifacts

- `src/Barc.Core/Orchestration/*.cs`, `src/Barc.Cli/Commands/RunCommand.cs`.
- Journal schema migration if new columns are needed.
- `tests/Barc.Core.Tests/Orchestration/*` end-to-end tests with fakes.

## Acceptance criteria

- [ ] A full maintenance run against a fixture repository with the fake provider and fake platform produces one
      draft proposal and a run report, with every task transition recorded.
- [ ] Killing the process after any single step and resuming yields the same final state as an uninterrupted run,
      with zero duplicate provider calls (ledger entry count) and zero duplicate proposals (platform fake count).
- [ ] A moved default branch between steps results in `Blocked` tasks with reason `stale-snapshot` and no execution.
- [ ] Cancellation releases all open reservations (ledger shows no `reserved` entries after exit).
- [ ] A run report is written for success, failure, timeout and cancellation (four tests).
- [ ] `--dry-run` never reaches `execute` or `publish` steps.

## Required tests

- Crash-injection theory test over every step id of the reference run plan.
- Resume adopts an existing proposal found by idempotency key instead of creating a second one.
- Run timeout produces resumable exit status and journal entry `timed-out`.
- Orchestrator cannot move a task to `Authorized` (only the policy engine/human can) — attempt throws.
- Deterministic step ordering: same inputs produce identical `RunPlan` (snapshot test).

## Security considerations

- Resume must never trust journal contents blindly: outputs are referenced by content hash and re-verified.
- Resumed `execute` steps re-check that authorization is still valid for the current plan hash; otherwise the
  task returns to `Planned`.
- The orchestrator runs in the trusted controller; it passes only workspace operations to the sandbox runner.

## Documentation updates

- `docs/architecture/overview.md` (pipeline section, mark orchestrator implemented).
- `docs/architecture/persistence-and-recovery.md` (resume semantics).
- `docs/reference/cli.md` (`barc run`).
- `docs/operations/troubleshooting.md` (resuming interrupted runs).

## Dependencies

- **Blocking** (must be done first):
  - [BARC-025](BARC-025.md) — Step journal for resumable workflows
  - [BARC-069](BARC-069.md) — barc discover and barc plan commands (dry run)
  - [BARC-080](BARC-080.md) — barc execute: run an authorized plan locally and emit a patch
  - [BARC-084](BARC-084.md) — Draft pull request creation and update with structured evidence
- **Optional** (useful, not required):
  - [BARC-086](BARC-086.md) — Reconciliation of proposal outcomes into task states

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
- Crash/resume test matrix runs in CI and passes on Linux.
- `barc run --help` documents every option and exit code.
