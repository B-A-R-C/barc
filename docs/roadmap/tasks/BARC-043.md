---
id: BARC-043
title: "Budget ledger with reservations, fail-closed"
milestone: M4
priority: critical
status: done
dependencies: [BARC-041, BARC-022]
optional_dependencies: []
complexity: large
risk: high
---

# BARC-043: Budget ledger with reservations, fail-closed

Milestone: [M4 — Budget and Cost Accounting](../roadmap.md#m4)

## Problem statement

Fail-closed budget enforcement (ADR-0011) requires that spending is reserved *before* a provider call, committed
with reported usage *after* it, and that concurrent tasks and crashes cannot cause overspend. Nothing in BARC
records reservations today.

## Objective

Implement an append-only budget ledger with reserve → commit → release semantics on top of the state store,
correct under concurrency and process crashes.

## Detailed implementation requirements

1. Ledger entry types (append-only, never updated in place): `Reserved`, `Committed`, `Released`, `Expired`,
   `Adjusted` (operator correction, requires actor and reason). Each entry carries reservation id, scope keys,
   amount (`Money`), cost kind, run id, task id, timestamp.
2. API (`IBudgetLedger`):
   - `TryReserveAsync(ReservationRequest)` → `Reservation` or `ReservationDenied` (reason, scope that failed,
     remaining amount). The request includes the worst-case `Money` and the set of scopes.
   - `CommitAsync(reservationId, CostRecord actual)` — records actual reported cost. If actual > reserved, the
     excess is still recorded (reality wins) and the scope is flagged `Overrun`, which blocks further
     reservations in that scope until an operator acknowledges it.
   - `ReleaseAsync(reservationId)` — returns an unused reservation.
3. Available amount for a scope = limit − committed − active reservations. A reservation succeeds only if it fits
   **every** listed scope; the check and the append happen in one transaction (atomic multi-scope reservation).
4. Concurrency: serialize reservations through a single SQLite write transaction (`BEGIN IMMEDIATE`); no
   check-then-act across transactions.
5. Crash safety: reservations have a lease expiry (default: task timeout + margin). Expired reservations are
   **not** released automatically: they become `Expired` and keep counting as spent until reconciled with provider
   usage or released by an operator (fail closed — the call may have happened).
6. Idempotency: every operation takes an idempotency key; replays return the original result.
7. Missing ledger state for the current period (e.g. lost store, ADR-0014) ⇒ the scope is treated as exhausted.
8. No dependence on wall-clock monotonicity for correctness; timestamps come from `TimeProvider`.

## Relevant components

- `src/Barc.Core/Budget/` — `IBudgetLedger`, entry and result types.
- `src/Barc.Persistence.Sqlite/` (from [BARC-022](BARC-022.md)) — ledger tables and migration.

## Proposed approach

Model the ledger as an event log; derive balances by query (with an index on scope and period). Keep limit
evaluation out of the ledger: limits arrive with the request from [BARC-044](BARC-044.md), so the ledger only
guarantees atomic, consistent accounting.

## Expected artifacts

- `IBudgetLedger.cs`, `LedgerEntry.cs`, `Reservation.cs`, `ReservationRequest.cs`, `ReservationDenied.cs`.
- `SqliteBudgetLedger.cs` + migration `000N_budget_ledger.sql`.
- Tests in `tests/Barc.Core.Tests/Budget/` (in-memory fake) and `tests/Barc.Persistence.Sqlite.Tests/`.

## Acceptance criteria

- [x] 100 concurrent reservations against a limit that fits 10 result in exactly 10 successes (SQLite test).
- [x] A reservation spanning two scopes where one is exhausted fails and appends nothing.
- [x] Commit with actual > reserved records the overrun and blocks the scope until acknowledged.
- [x] Expired leases keep counting as spent; release by operator requires actor and reason.
- [x] Replaying an operation with the same idempotency key returns the original result and appends nothing.
- [x] Ledger entries are never updated or deleted (verified by a trigger or test on the table).

## Required tests

- Reserve/commit/release happy path and balance arithmetic.
- Concurrency test with parallel tasks against one database file.
- Simulated crash: reserve, drop process state, reopen store → reservation still counts.
- Lost-store scenario → scope reported exhausted.
- Cross-currency reservation against a scope in another currency → denied, never converted.

## Implementation notes

- **One engine, two storages.** All accounting rules live in `BudgetLedger` (`Barc.Core.Budget`) on top of
  `ILedgerStorage`, which only offers serialized sessions, appends and queries. `SqliteLedgerStorage` (one
  `BEGIN IMMEDIATE` transaction per operation) and `InMemoryLedgerStorage` pass the same contract suite. The spec
  named the SQLite class `SqliteBudgetLedger`; the split makes it a storage instead.
- **Two entry kinds added.**
  - `Initialized`: requirement 7 is implemented as explicit operator initialization. A new or lost store has no
    such entry, so every reservation is denied until a human initializes it (ADR-0014's "until an operator
    restores or resets").
  - `OverrunAcknowledged`: makes unblocking an overrun scope an audited entry instead of an overloaded `Adjusted`.
- **Expiry is recorded lazily.** `Expired` entries are appended by the next *successful* operation that touches the
  reservation's scopes, so a denied reservation still appends nothing. Expired and active reservations count the
  same, so when the entry is written never affects a decision.
- **Commit closes the reservation.** There is no separate release of the unused remainder; the balance replaces the
  reserved amount with the actual one.
- **Idempotency covers denials.** A replayed denied reservation returns the original denial even if room has since
  become available. Reusing a key for a different request raises `IdempotencyKeyReusedException`.
- **Operator-only operations** (initialize, release expired, acknowledge overrun, adjust) require a `Human` actor and
  a reason.
- **Crash test.** "Drop process state, reopen" is covered by reopening the store from a new instance. Process-kill
  atomicity of SQLite transactions is already proven by BARC-022's crash test.

## Security considerations

Budget exhaustion attacks ([BARC-048](BARC-048.md)) and runaway agents are bounded only if this ledger is correct
under concurrency. Treating expired and unknown state as spent closes the "crash to reset the budget" loophole.
Operator adjustments are audited.

## Documentation updates

- `docs/architecture/budget.md` — ledger semantics, state diagram of a reservation.
- `docs/architecture/persistence-and-recovery.md` — ledger recovery behavior.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-041](BARC-041.md) — Usage and cost model: token usage and cost records by kind
  - [BARC-022](BARC-022.md) — State store port and SQLite implementation with schema migrations
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
- A Mermaid state diagram of reservation states in `docs/architecture/budget.md` matches the implemented entry types.
