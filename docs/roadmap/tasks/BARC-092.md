---
id: BARC-092
title: "Repository locks and conflicting-change detection"
milestone: M9
priority: high
status: planned
dependencies: [BARC-090]
optional_dependencies: []
complexity: medium
risk: medium
---

# BARC-092: Repository locks and conflicting-change detection

Milestone: [M9 — Autonomous Operation and Budget-Aware Scheduling](../roadmap.md#m9)

## Problem statement

Two BARC runs (scheduled and reactive, or two CI jobs) may operate on the same repository at once. Without
coordination they can plan overlapping changes, open conflicting pull requests or corrupt shared state.

## Objective

Guarantee at most one mutating run per repository at a time and prevent tasks whose change sets overlap with
open BARC proposals or with each other from executing concurrently.

## Detailed implementation requirements

1. Repository lock in the state store: `(repository id, holder run id, acquired-at, lease expiry)`; acquired
   transactionally before the first `execute` step; renewed by heartbeat; expires after `lease = task_timeout + 5m`.
2. Non-mutating steps (analysis, discovery, planning) may run without the lock; `execute` and `publish` require it.
3. A run that cannot acquire the lock marks its pending executions `Blocked` (reason `repository-locked`) and ends.
4. Stale lock takeover only after lease expiry, recorded in the audit log with the previous holder.
5. Conflict detection: before authorization, compute each plan's declared file set; before publish, compute the
   actual diff file set. Two tasks conflict if file sets intersect or if either touches a file in an open BARC
   proposal (from reconciliation, [BARC-086](BARC-086.md)).
6. On conflict, the lower-priority task becomes `Blocked` (reason `conflicting-change`, referencing the other task).
7. In GitHub Actions, additionally document a workflow `concurrency` group per repository as defense in depth;
   the state-store lock remains authoritative.
8. Expose lock state in `barc state` ([BARC-029](BARC-029.md)).

## Relevant components

- `Barc.Core.Orchestration.Locking` (new), state store port, `Barc.Persistence.Sqlite`.
- Planner output (BARC-066) for declared file sets; change-set extraction (BARC-075) for actual sets.

## Proposed approach

Use SQLite transactions with a conditional insert/update for lease acquisition (single store per ADR-0014).
Conflict detection is a pure function over file sets so it can be tested exhaustively.

## Expected artifacts

- `src/Barc.Core/Orchestration/Locking/*.cs`, storage migration, tests.

## Acceptance criteria

- [ ] Two orchestrator instances against one store: exactly one acquires the lock (concurrency test, 100 iterations).
- [ ] An expired lease can be taken over; an unexpired one cannot.
- [ ] Overlapping tasks: the lower-priority task is `Blocked` with a reference to the conflicting task.
- [ ] A task touching a file in an open BARC proposal is never executed.
- [ ] Lock holder and expiry are visible via `barc state`.

## Required tests

- Lease acquisition race test with parallel tasks.
- Heartbeat renewal keeps the lock past the initial lease.
- Conflict function: disjoint, overlapping, rename (old/new path both count) cases.

## Security considerations

- Lock takeover is audited; a malicious or buggy run cannot steal an active lease.
- File-set comparison uses normalized repository-relative paths (same normalizer as path policy, BARC-011).

## Documentation updates

- `docs/architecture/persistence-and-recovery.md` (locking).
- `docs/operations/troubleshooting.md` (stuck locks).
- `docs/operations/github-actions.md` (concurrency groups).

## Dependencies

- **Blocking** (must be done first):
  - [BARC-090](BARC-090.md) — Run orchestrator: end-to-end pipeline with checkpoints and resume
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
- Concurrency test is stable (no flakiness across 20 consecutive CI runs).
