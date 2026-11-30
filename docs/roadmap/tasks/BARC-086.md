---
id: BARC-086
title: "Reconciliation of proposal outcomes into task states"
milestone: M8
priority: high
status: planned
dependencies: [BARC-022, BARC-061, BARC-084]
optional_dependencies: []
complexity: medium
risk: medium
---

# BARC-086: Reconciliation of proposal outcomes into task states

Milestone: [M8 — GitHub Integration](../roadmap.md#m8)

## Problem statement

Humans accept or reject BARC proposals on the platform (merge, close, request changes). BARC must reflect these
outcomes in task states — `Completed` only through an external/human action (ADR-0010, ADR-0012) — and remember
rejections so the same proposal is not repeated.

## Objective

Implement reconciliation that reads the state of BARC proposals and updates tasks, suppression memory and metrics
idempotently, and that can rebuild essential state from platform metadata when the store is missing.

## Detailed implementation requirements

1. `ProposalReconciler.ReconcileAsync(repository)` lists BARC proposals (by label and metadata block/trailers from
   [BARC-083](BARC-083.md)/[BARC-084](BARC-084.md)) and maps each to the owning task.
2. Mapping rules:
   - merged by a human or by platform automation configured by humans → `Review → Completed`, actor `External`;
   - closed without merge → `Review → Rejected`, actor `External` (or `Human` when the closer is known), and the
     task's fingerprints are added to suppression memory ([BARC-061](BARC-061.md)) with the configured cooldown;
   - review "changes requested" → `Review → Planned` with reviewer comments attached as untrusted input for
     re-planning (fresh authorization required);
   - head branch deleted or base changed incompatibly → `Superseded` when a newer task covers the fingerprints.
3. Merges performed by the BARC App identity itself are treated as a policy violation: logged as a security event
   and *not* mapped to `Completed` (BARC never merges; ADR-0012).
4. Orphan proposals (metadata present, no task in store) recreate a minimal task record in `Review` from metadata,
   so loss of the store does not cause duplicate proposals (ADR-0014).
5. Idempotent: reconciliation applied twice yields the same state and no duplicate audit events.
6. Reverted merges (a later commit reverting a BARC commit, detected by trailers/`Revert` metadata) are recorded
   as `reverted` outcome for metrics ([BARC-097](BARC-097.md)).

## Relevant components

- `Barc.Core.Platforms.ProposalReconciler`; state store ([BARC-022](BARC-022.md)); audit log ([BARC-023](BARC-023.md)).

## Proposed approach

Separate observation (list and classify proposals) from application (transition tasks) so classification can be
tested on fixtures of platform data.

## Expected artifacts

- Reconciler, classification rules, orphan recovery, revert detection.

## Acceptance criteria

- [ ] Merged, closed, changes-requested and superseded fixtures produce the specified transitions and actors.
- [ ] A merge by the BARC identity is not mapped to `Completed` and raises a security audit event.
- [ ] Rejected fingerprints are suppressed for the configured cooldown.
- [ ] Running reconciliation twice produces no additional transitions or audit events.
- [ ] With an empty store, open BARC proposals are recovered as tasks in `Review` and no duplicate proposal is opened.

## Required tests

- Classification tests per rule; idempotency; orphan recovery end-to-end with the in-memory platform; revert detection.

## Security considerations

Reviewer comments are untrusted input (anyone may comment on public repositories); only comments from users with
write access count as review decisions, and comment text is passed to planning only as delimited untrusted data.
Metadata blocks in PR bodies can be edited by humans — verify task ids against trailers on the commits BARC
created and against the store.

## Documentation updates

- `docs/architecture/task-lifecycle.md` — external transitions.
- `docs/architecture/persistence-and-recovery.md` — reconciliation and recovery.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-022](BARC-022.md) — State store port and SQLite implementation with schema migrations
  - [BARC-061](BARC-061.md) — Suppression memory: rejected fingerprints, cooldowns and maintainer suppressions
  - [BARC-084](BARC-084.md) — Draft pull request creation and update with structured evidence
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
