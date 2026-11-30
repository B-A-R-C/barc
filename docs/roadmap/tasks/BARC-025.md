---
id: BARC-025
title: "Step journal for resumable workflows"
milestone: M2
priority: high
status: planned
dependencies: [BARC-022, BARC-024]
optional_dependencies: []
complexity: medium
risk: medium
---

# BARC-025: Step journal for resumable workflows

Milestone: [M2 — Domain Core, Persistence and Audit](../roadmap.md#m2)

## Problem statement

A run spans many steps (snapshot, analysis, provider calls, execution, validation, publishing) and may be killed
by CI timeouts or runner loss. Without a journal, BARC either repeats completed (paid) work or loses track of
side effects.

## Objective

Implement a step journal that makes multi-step workflows resumable and recovery deterministic.

## Detailed implementation requirements

1. `RunJournal` records steps: `{ RunId, StepName, Sequence, Status: Started|Succeeded|Failed|Compensated,
   InputDigest, OutputRef, StartedAt, FinishedAt, Error }`.
2. `IJournaledStep<TIn, TOut>` contract: steps declare whether they are *pure* (safe to recompute), *idempotent*
   (safe to repeat via [BARC-024](BARC-024.md) keys) or *compensatable* (have an explicit undo, e.g. release a
   budget reservation, delete an unpublished branch).
3. Resume algorithm: skip `Succeeded` steps whose `InputDigest` still matches; re-run `Started` idempotent steps;
   for `Started` non-idempotent steps run compensation, then re-run; if the snapshot became stale
   ([BARC-026](BARC-026.md)), abort and compensate rather than resume.
4. Step outputs larger than 64 KiB are stored by reference (content-addressed blob table) not inline.
5. `barc state run show <run-id>` displays the journal (read-only; may be delivered with [BARC-029](BARC-029.md)).

## Relevant components

- `Barc.Core.Runs` (journal types, executor), `Barc.Persistence.Sqlite` (tables, blob store).

## Proposed approach

A small `JournaledWorkflowExecutor` drives an ordered list of steps; orchestration ([BARC-090](BARC-090.md)) builds
on it later. Keep it synchronous per run (no parallel steps in v1).

## Expected artifacts

- Executor, journal types, migration, tests with crash injection via a step that throws a simulated kill.

## Acceptance criteria

- [ ] After a simulated crash at each step boundary, resume yields the same final state as an uninterrupted run.
- [ ] Paid (provider) steps that succeeded are never re-executed on resume (counting fake).
- [ ] Compensation runs for interrupted non-idempotent steps and is journaled.
- [ ] Stale snapshot on resume aborts with compensation and a clear reason.

## Required tests

- Crash-at-every-boundary test matrix; input digest change forces recompute; blob reference round trip.

## Security considerations

Resumed runs must re-check authorization and policy hash: if the effective policy changed since the run started,
the run aborts (policy changes are never applied mid-run silently).

## Documentation updates

- `docs/architecture/persistence-and-recovery.md` — journal and recovery semantics, with a sequence diagram.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-022](BARC-022.md) — State store port and SQLite implementation with schema migrations
  - [BARC-024](BARC-024.md) — Run identity, idempotency keys and duplicate-run detection
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
