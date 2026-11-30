# Persistence, idempotency, error handling and recovery

> **Status:** Planned (M2). In 0.1 nothing is persisted; the domain types that will be stored exist in
> `Barc.Core`. Persistence strategy: [ADR-0014](../decisions/0014-persistence-strategy.md) (Proposed — storage
> location in hosted CI is an open decision).

## 1. What is stored

| Data | Purpose | Retention |
|---|---|---|
| Findings and observations | Dedup, staleness, history | Until superseded + `logging.retention` |
| Tasks, plans, attempts, transitions | Lifecycle, audit | Indefinite (small) |
| Suppressions and rejection memory | Avoid repeated proposals | Cooldown / indefinite |
| Budget ledger (reservations, commits, releases) | Enforcement and reporting | ≥ 13 months |
| Run records and step journal | Idempotency, resume | `logging.retention` |
| Audit log (hash-chained) | Tamper-evident decision history | Indefinite |

Large artifacts (logs, diffs, reports) are stored as files or CI artifacts and referenced by content hash.

## 2. State store

`IStateStore` (port in `Barc.Core`) with an embedded SQLite implementation ([BARC-022](../roadmap/tasks/BARC-022.md)):
versioned forward-only migrations, `PRAGMA foreign_keys=ON`, WAL mode, a single writer per store, and
transactions for every multi-record change. The audit log ([BARC-023](../roadmap/tasks/BARC-023.md)) is append-only;
each entry stores the SHA-256 of the previous entry so truncation or edits are detectable.

## 3. Idempotency

- **Run identity** ([BARC-024](../roadmap/tasks/BARC-024.md)): `run key = hash(trigger kind, trigger id or schedule
  slot, repository, commit SHA, effective policy hash)`. A second run with the same key is a no-op that reports
  the first run.
- **Event deliveries** are deduplicated by platform delivery id ([BARC-088](../roadmap/tasks/BARC-088.md)).
- **External side effects** carry idempotency markers: branch names derive from the task id; PR bodies and commit
  trailers carry `Barc-Task:` and `Barc-Fingerprint:`; before creating a PR, BARC searches for an existing one with
  the same task id.
- **Provider calls** are not assumed idempotent; a retried call is a new, separately metered call.

## 4. Resumable workflows

Runs are sequences of journaled steps ([BARC-025](../roadmap/tasks/BARC-025.md)). Each step records
`started → succeeded | failed` with inputs and outputs (by hash). On restart the orchestrator replays from the last
succeeded step, re-validating preconditions (commit unchanged, authorization still valid, budget reservation still
held). Steps with external side effects check for the effect before redoing it.

## 5. Error handling

| Class | Example | Handling |
|---|---|---|
| Invalid input | Bad configuration, malformed model output | Fail the step with diagnostics; never "repair" silently |
| Policy violation | Diff touches a protected path | Fail the attempt, record a security event, no retry with the same plan |
| Transient external | HTTP 429/5xx, network reset | Bounded retry with backoff and jitter ([BARC-053](../roadmap/tasks/BARC-053.md)); budget re-reserved per call |
| Budget | Reservation refused | Task → `Blocked` (budget); not a failure |
| Timeout / cancellation | Task timeout, Ctrl+C, runner killed | Terminate process tree, record partial results, task → `Failed` |
| Internal bug | Unexpected exception | Exit code 70, full diagnostics, no partial publish |

Failures are always visible in the run report; no step converts a failure into success.

## 6. State loss

Loss of the store must never cause unauthorized actions. On an empty store BARC: treats the current budget period
as exhausted until an operator acknowledges (fail-closed); rebuilds open-proposal state from platform metadata
(`Barc-Task` trailers); re-discovers findings, which then deduplicate against open proposals.
