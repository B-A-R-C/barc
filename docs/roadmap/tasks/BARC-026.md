---
id: BARC-026
title: "Repository snapshot identity and staleness detection"
milestone: M2
priority: high
status: done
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

- [x] Any configuration or policy change makes the snapshot `Stale`.
- [x] Head movement touching only out-of-scope paths is `StaleButCompatible`.
- [x] Scope intersection uses the BARC-011 matcher.
- [x] Invalid commit ids are rejected.

## Required tests

- Table-driven evaluator tests; snapshot id determinism golden vector.

## Implementation notes

- **Location.** `Barc.Core.Repositories`: `CommitId`, `SnapshotId`, `RepositorySnapshot`, `ConfigurationHash`,
  `Staleness`, `StalenessResult`, `StalenessEvaluator`. Pure; no I/O, no clock.
- **Snapshot id.** `snap1:` + SHA-256 over `{"v":1,"repository":…,"branch":…,"commit":…,"configuration":…,"policy":…}`,
  using the fingerprint v1 string escaping and strict UTF-8. `CapturedAt` is excluded so the same state captured twice
  has the same id. Golden vectors (ASCII and non-ASCII branch) come from an independent Python computation.
- **Repository identity** is the controller-supplied `owner/name` (as in BARC-014's per-repository overrides), held as a
  `RepositoryPath`. Branch names follow a conservative subset of git's ref-name rules.
- **Commit ids** must be exactly 40 or 64 hex characters and are normalized to lowercase; `HEAD`, refs, option-like
  text and full-width digits are rejected. The default value is rejected by `RepositorySnapshot`.
- **Configuration hash.** `sha256:` over `<path>\0<sha256(bytes)>\n` lines ordered by path; only paths matching
  `.barc/config.yaml` or `.barc/tasks/**` (BARC-011 semantics, so `.barc/tasks` itself also matches) are accepted,
  duplicates are rejected, and no files hash to SHA-256 of the empty string.
- **Evaluator signature.** `Evaluate(bound, current, changedPaths, scope)`: the spec's `currentHead` is a full current
  snapshot, because configuration and policy hashes must be compared too, and the task's scope is passed explicitly
  as a `PathPatternSet`. Unknown changed paths (`null`) after head movement are `Stale` (fail closed). A different
  repository or branch is `Stale`.
- **Aggregate binding.** `TaskAuthorized` and `TaskAttemptStarted` now require a `snap1:` id (also on replay), replacing
  the free-form snapshot strings of BARC-021. The event payload type stays `string`, so stored rows are unchanged.
- **Not yet wired.** Capturing snapshots and calling the evaluator before execution is orchestration work
  (BARC-031 provides the workspace and changed paths; BARC-060 onward use it).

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
