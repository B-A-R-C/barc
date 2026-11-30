---
id: BARC-026
title: "Repository snapshot identity and staleness detection"
milestone: M2
priority: high
status: planned
dependencies: [BARC-011, BARC-021]
optional_dependencies: []
complexity: small
risk: low
---

# BARC-026: Repository snapshot identity and staleness detection

Milestone: [M2 — Domain Core, Persistence and Audit](../roadmap.md#m2)

## Problem statement

Findings, plans and authorizations refer to a repository state. If the default branch moves, a plan authorized for
commit A may conflict with or be meaningless at commit B; findings may already be fixed. BARC needs an explicit
snapshot identity and staleness rules.

## Objective

Define `RepositorySnapshot` identity and staleness detection used across planning, execution and publishing.

## Detailed implementation requirements

1. `RepositorySnapshot { RepositoryId, Commit (40/64-hex SHA), Branch, ConfigurationHash, PolicyHash, CapturedAt }`
   with a `SnapshotId` = SHA-256 over canonical fields.
2. `ConfigurationHash` covers `.barc/config.yaml` and `.barc/tasks/**` bytes at the commit; `PolicyHash` is the
   central policy content hash ([BARC-013](BARC-013.md)).
3. `StalenessEvaluator.Evaluate(snapshot, currentHead, changedPaths)` returns `Fresh`, `StaleButCompatible`
   (head moved, no changed path intersects the task's scope) or `Stale` (scope paths changed, configuration or
   policy hash changed).
4. Authorization records ([BARC-021](BARC-021.md)) bind to `SnapshotId`; execution must call the evaluator and
   refuse on `Stale`.
5. Commit ids are validated (hex, length 40 or 64) — never passed to a shell.

## Relevant components

- `Barc.Core.Repositories` (`RepositorySnapshot`, `SnapshotId`, `StalenessEvaluator`).

## Proposed approach

Pure domain logic; obtaining `changedPaths` between commits is the workspace's job ([BARC-031](BARC-031.md),
[BARC-072](BARC-072.md)) and is passed in.

## Expected artifacts

- Domain types and tests.

## Acceptance criteria

- [ ] Any configuration or policy change makes the snapshot `Stale`.
- [ ] Head movement touching only out-of-scope paths is `StaleButCompatible`.
- [ ] Scope intersection uses the BARC-011 matcher.
- [ ] Invalid commit ids are rejected.

## Required tests

- Table-driven evaluator tests; snapshot id determinism golden vector.

## Security considerations

Binding authorization to configuration and policy hashes prevents a change in `.barc/config.yaml` (e.g. widening
paths) from applying to an already authorized task.

## Documentation updates

- `docs/architecture/task-lifecycle.md` (staleness), `docs/architecture/persistence-and-recovery.md`.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-011](BARC-011.md) — Glob path matcher with specified, tested semantics
  - [BARC-021](BARC-021.md) — Task aggregate completion: plans, attempts, authorization records and risk changes
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
