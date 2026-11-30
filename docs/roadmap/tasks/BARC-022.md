---
id: BARC-022
title: "State store port and SQLite implementation with schema migrations"
milestone: M2
priority: critical
status: planned
dependencies: [BARC-020, BARC-021]
optional_dependencies: []
complexity: large
risk: medium
---

# BARC-022: State store port and SQLite implementation with schema migrations

Milestone: [M2 — Domain Core, Persistence and Audit](../roadmap.md#m2)

## Problem statement

Findings, tasks and their histories exist only in memory. ADR-0014 (proposed) chooses an embedded SQLite store
behind a port so that state survives runs, transactions protect budgets and journals, and the store can be
replaced later.

## Objective

Define the state store port in `Barc.Core` and implement it with SQLite in a new `Barc.Persistence.Sqlite`
assembly, including versioned migrations.

## Detailed implementation requirements

1. Port `IStateStore` with unit-of-work semantics: `BeginAsync()` → `IStateTransaction` exposing repositories for
   findings (by id, by fingerprint), tasks (save/load aggregate incl. history), and a generic key/value for
   suppression and run metadata; `CommitAsync`/dispose-rollback.
2. Optimistic concurrency: tasks carry a `Version`; saving a stale version fails with `ConcurrencyConflictException`.
3. SQLite implementation using `Microsoft.Data.Sqlite` (justify in `Directory.Packages.props`); WAL mode;
   `foreign_keys=ON`; parameterized SQL only; no ORM.
4. Migrations: numbered embedded `.sql` scripts, `schema_migrations` table with script hash; startup refuses to run
   if an applied script's hash changed or if the database is newer than the binary supports.
5. Store location is supplied by the controller (`--state <path>` / `BARC_STATE_PATH`); default
   `~/.local/state/barc/<repo-id>.db` (platform-appropriate). Never inside the repository working tree.
6. Task history is stored as rows (one per transition), not a serialized blob, so it can be queried and audited.
7. Provide an in-memory implementation of the port for tests (`Barc.Core` test helpers).

## Relevant components

- `Barc.Core.Persistence` (port, exceptions), new `src/Barc.Persistence.Sqlite/` project, `Barc.Cli` wiring.
- Domain types from [BARC-020](BARC-020.md) and [BARC-021](BARC-021.md).

## Proposed approach

Write a shared contract test suite (`StateStoreContractTests`) run against both the in-memory and SQLite
implementations to guarantee equivalent behavior.

## Expected artifacts

- Port types, SQLite project + migrations, contract tests, new test project `tests/Barc.Persistence.Sqlite.Tests`.

## Acceptance criteria

- [ ] Contract tests pass for both implementations.
- [ ] A rolled-back transaction leaves no partial state.
- [ ] Concurrent save of the same task version: exactly one succeeds.
- [ ] Modified migration script hash is detected and refuses startup.
- [ ] Store path inside the repository root is rejected.
- [ ] `Barc.Core` still has no package references (architecture test).

## Required tests

- Contract suite; migration tests (fresh, upgrade, tampered, newer-than-binary); concurrency test with two
  connections; crash simulation (process kill during transaction in a child process) leaves a consistent DB.

## Security considerations

The database contains audit history and budget data; file permissions should be user-only (0600 on Unix).
All SQL is parameterized. Repository content (titles, descriptions) stored as data is untrusted when read back.

## Documentation updates

- `docs/architecture/persistence-and-recovery.md` — schema overview, transactions, location.
- `docs/decisions/0003-dotnet-platform-and-assembly-layout.md` is not edited; note the new assembly in
  `docs/development/project-structure.md`.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-020](BARC-020.md) — Finding fingerprint algorithm v1
  - [BARC-021](BARC-021.md) — Task aggregate completion: plans, attempts, authorization records and risk changes
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
