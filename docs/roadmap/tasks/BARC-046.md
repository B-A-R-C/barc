---
id: BARC-046
title: "Execution governor: wall-clock, token and concurrency limits"
milestone: M4
priority: high
status: planned
dependencies: [BARC-044]
optional_dependencies: []
complexity: medium
risk: medium
---

# BARC-046: Execution governor: wall-clock, token and concurrency limits

Milestone: [M4 — Budget and Cost Accounting](../roadmap.md#m4)

## Problem statement

Money is not the only resource an agent can exhaust: wall-clock time, tokens and concurrent tasks must be bounded
(`budget.execution.*`, `budget.tokens.*`). Limits must be enforced by the controller, not requested politely
from the model or a subprocess.

## Objective

Provide an execution governor that enforces task and run timeouts, token limits and the maximum number of
concurrently executing tasks, with cooperative cancellation and a hard stop.

## Detailed implementation requirements

1. `ExecutionGovernor` creates a `GovernedScope` per run and per task, each with a linked `CancellationToken`
   that fires at the effective timeout (minimum of central policy and repository configuration).
2. Concurrency: a run-level semaphore sized `max_concurrent_tasks`; acquisition respects cancellation and is
   released on all paths (`await using`).
3. Hard stop: if a governed operation does not complete within a grace period (default 30 s) after
   cancellation, the scope is marked `Abandoned` and the caller must treat any external side effects as
   unknown (e.g. budget reservations stay counted, per [BARC-043](BARC-043.md)).
4. Token accounting: the scope tracks reported tokens per task and run; exceeding a limit cancels the scope and
   prevents new reservations (token reservations go through the ledger per [BARC-044](BARC-044.md)).
5. Every stop records a reason (`timeout`, `token-limit`, `run-cancelled`, `operator-cancelled`) for the run
   report and the task transition to `Failed` or `Blocked`.
6. All timing uses `TimeProvider` so tests use a fake clock.

## Relevant components

- `src/Barc.Core/Execution/ExecutionGovernor.cs`, `GovernedScope.cs`, `StopReason.cs`.
- Consumers: gateway [BARC-056](BARC-056.md), sandbox runner (M7), orchestrator [BARC-090](BARC-090.md).

## Proposed approach

Compose standard primitives (`CancellationTokenSource.CancelAfter` with `TimeProvider`, `SemaphoreSlim`) behind a
small API; no custom thread management. Process-level termination of sandboxed commands is handled by
[BARC-073](BARC-073.md); the governor only signals and records.

## Expected artifacts

- Governor types and tests in `tests/Barc.Core.Tests/Execution/`.

## Acceptance criteria

- [ ] With a fake clock, a task scope is cancelled exactly at its timeout and records `timeout`.
- [ ] With `max_concurrent_tasks: 1`, a second task waits until the first releases, verified deterministically.
- [ ] Exceeding the per-task token limit cancels the task scope and records `token-limit`.
- [ ] A non-cooperative operation is marked `Abandoned` after the grace period.
- [ ] Run cancellation cancels all child task scopes.

## Required tests

- Timeout, token limit, run cancellation, operator cancellation; release of semaphore on exception.
- Effective timeout = minimum of layers.

## Security considerations

Prevents runaway loops and resource exhaustion attacks embedded in repository content (e.g. prompts that induce
endless tool use). Abandoned scopes are treated pessimistically.

## Documentation updates

- `docs/architecture/budget.md` — non-monetary limits.
- `docs/architecture/agent-execution.md` — cancellation and hard stops.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-044](BARC-044.md) — Hierarchical budget scopes and period accounting
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.

