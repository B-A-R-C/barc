# Persistence, idempotency, error handling and recovery

> **Status:** Implemented: the state store port, the SQLite store with migrations, and the in-memory store
> ([BARC-022](../roadmap/tasks/BARC-022.md)) for findings, tasks and key/values; the budget ledger tables
> ([BARC-043](../roadmap/tasks/BARC-043.md)). No CLI command uses it yet ([BARC-029](../roadmap/tasks/BARC-029.md)).
> Planned: audit log, run identity, step journal.
> Persistence strategy: [ADR-0014](../decisions/0014-persistence-strategy.md) (Proposed — storage location in hosted
> CI is an open decision).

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

`IStateStore` (port in `Barc.Core.Persistence`) has two implementations that pass the same contract test suite:
`SqliteStateStore` (`Barc.Persistence.Sqlite`) and `InMemoryStateStore` (tests and dry runs).

**Unit of work.** All access happens in an `IStateTransaction` that exposes `Tasks`, `Findings` and `Values`
(namespaced key/values for suppressions and run metadata). Changes become visible only on `CommitAsync`; disposing
without committing discards everything, including after a conflict. In SQLite every transaction is
`BEGIN IMMEDIATE`: it takes the write lock up front, so transactions are serialized and two writers never deadlock
on a lock upgrade; a waiting writer retries for up to 30 seconds.

**Tasks are stored as their events.** One row per `TaskEvent` (`task_events`: kind, actor, reason, timestamp,
resulting state, JSON payload), plus a `tasks` row with denormalized `state`/`risk` for queries. Loading replays
the events through `EngineeringTask.Rehydrate`, so a tampered or corrupted history raises
`CorruptTaskHistoryException` instead of producing a task that violates the lifecycle. Database triggers make
`task_events` append-only (`UPDATE`/`DELETE` abort).

**Optimistic concurrency.** A stored task's version is `1 + event count`; `0` means "not stored yet". `SaveAsync(task,
expectedVersion)` creates the task when `expectedVersion` is `0` and otherwise appends the new events only if the
stored version still equals `expectedVersion`; anything else raises `ConcurrencyConflictException`.

**Schema and migrations.** STRICT tables `tasks`, `task_events`, `findings` (full finding as JSON, indexed by
fingerprint) and `key_values`. Migrations are numbered SQL files embedded in the assembly
(`src/Barc.Persistence.Sqlite/Migrations/`) and recorded in `schema_migrations` with their SHA-256. Opening a
database **refuses to start** if an applied migration's script changed or if the database was migrated by a newer
BARC version. Migrations are never edited after release; changes are new migrations.

**Location** (`StateStoreLocation`). Precedence: explicit path (the future `--state` option), `BARC_STATE_PATH`,
then the platform default — `$XDG_STATE_HOME/barc/` or `~/.local/state/barc/` on Linux,
`~/Library/Application Support/barc/state/` on macOS, `%LOCALAPPDATA%\barc\state\` on Windows — with file name
`<repository-id>.db`. A path inside the repository working tree is rejected: repository content is untrusted and must
never contain or reach BARC's state. On Unix the directory is created `0700` and the file `0600`.

**Durability.** WAL journal with `synchronous = FULL`. A test kills a child process in the middle of a transaction
and verifies that none of its changes are visible and `PRAGMA integrity_check` passes.

**Budget ledger** (migration `0002_budget_ledger.sql`): `ledger_entries`, `ledger_entry_scopes` (indexed by scope)
and `ledger_operations` (idempotency outcomes), all append-only. Amounts are stored as invariant decimal text
and summed in C#, never as floating point. A reservation that was written before a crash keeps counting as
spent after reopening, because the commit or release never happened.

The audit log ([BARC-023](../roadmap/tasks/BARC-023.md)) will add a hash chain across all entries so that truncation
or edits are detectable even by someone who bypasses the triggers.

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
succeeded step, re-validating preconditions (authorization still valid, budget reservation still held, and the
bound repository snapshot not `Stale`). Steps with external side effects check for the effect before redoing it.

The snapshot check is implemented as a pure function ([BARC-026](../roadmap/tasks/BARC-026.md),
`StalenessEvaluator` in `Barc.Core.Repositories`; rules in [task-lifecycle.md](task-lifecycle.md#snapshots-and-staleness)).
Persisted authorizations and attempts store the `snap1:` snapshot id in their event payloads, and replay rejects any
other format, so a resumed run can always tell which repository state, configuration and policy an authorization was
granted for. Storing the snapshot records themselves (to show *what* changed) is part of run records
([BARC-024](../roadmap/tasks/BARC-024.md)).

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

Loss of the store must never cause unauthorized actions. On an empty store BARC: denies every budget reservation
until an operator explicitly initializes the ledger, recording who and why (implemented: `IBudgetLedger.InitializeAsync`,
fail-closed); rebuilds open-proposal state from platform metadata
(`Barc-Task` trailers); re-discovers findings, which then deduplicate against open proposals.
