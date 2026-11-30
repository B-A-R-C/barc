---
id: BARC-024
title: "Run identity, idempotency keys and duplicate-run detection"
milestone: M2
priority: high
status: planned
dependencies: [BARC-022]
optional_dependencies: []
complexity: medium
risk: medium
---

# BARC-024: Run identity, idempotency keys and duplicate-run detection

Milestone: [M2 — Domain Core, Persistence and Audit](../roadmap.md#m2)

## Problem statement

CI retries, duplicate webhook deliveries and manual re-runs can start the same work twice, causing duplicate
spending or duplicate pull requests. BARC needs a stable notion of "run" and idempotency for side-effecting steps.

## Objective

Introduce run identity and idempotency keys, and detect duplicate runs before any side effect.

## Detailed implementation requirements

1. `RunId` (Guid v7) plus `RunKey` — a deterministic key derived from trigger type, trigger identifier (e.g.
   workflow run id + attempt, delivery id, manual request id), repository id and snapshot commit.
2. `IStateStore` gains `TryStartRun(RunKey, RunId)` which atomically records the run or returns the existing run
   and its status.
3. Behavior for an existing `RunKey`: if finished → no-op with exit code `0` and a log line; if running and
   heartbeat fresh (< 2 × heartbeat interval) → refuse (exit `1`, "duplicate run in progress"); if stale →
   eligible for resume ([BARC-025](BARC-025.md)).
4. Side-effecting operations (budget reservation, branch push, PR creation, issue creation) take an
   `IdempotencyKey` = `RunKey` + step name + subject id, recorded with the outcome; re-execution returns the
   recorded outcome instead of acting again.
5. Heartbeats: running runs update `last_heartbeat_at` every 30 s (configurable for tests via `TimeProvider`).

## Relevant components

- `Barc.Core.Runs` (`RunId`, `RunKey`, `IdempotencyKey`, `RunRecord`), `Barc.Persistence.Sqlite`.

## Proposed approach

Use a unique index on `run_key` and on `idempotency_key` to make concurrency safety a database guarantee.

## Expected artifacts

- Types, migration, store methods, tests using `FakeTimeProvider`-style test clock (hand-written, no package).

## Acceptance criteria

- [ ] Two concurrent `TryStartRun` with the same key: exactly one starts.
- [ ] Re-running a finished run key performs no side effects (verified with a counting fake).
- [ ] Stale-heartbeat detection works with an injected clock.
- [ ] Idempotency records survive process restart (SQLite test).

## Required tests

- Concurrency test, duplicate-finished test, stale-heartbeat test, idempotent side-effect replay test.

## Security considerations

Run keys from external triggers (delivery ids) are untrusted strings: validate length and charset before use.
Duplicate detection is also a budget-exhaustion defense ([BARC-048](BARC-048.md)).

## Documentation updates

- `docs/architecture/persistence-and-recovery.md` — run identity and idempotency.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-022](BARC-022.md) — State store port and SQLite implementation with schema migrations
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
