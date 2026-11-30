---
id: BARC-021
title: "Task aggregate completion: plans, attempts, authorization records and risk changes"
milestone: M2
priority: critical
status: done
dependencies: [BARC-003]
optional_dependencies: []
complexity: medium
risk: medium
---

# BARC-021: Task aggregate completion: plans, attempts, authorization records and risk changes

Milestone: [M2 — Domain Core, Persistence and Audit](../roadmap.md#m2)

## Problem statement

`EngineeringTask` (src/Barc.Core/Tasks/EngineeringTask.cs) is a skeleton: it has id, title, fixed risk, state and
history. The lifecycle needs plans, execution attempts, authorization records, source findings and risk changes
to be auditable and enforceable — e.g. authorization must apply to a specific plan revision and repository state.

## Objective

Complete the task aggregate so that every lifecycle invariant from ADR-0010 is enforced by the domain model.

## Detailed implementation requirements

1. Add to `EngineeringTask`:
   - `Origin` — finding fingerprints (≥ 1) or an explicit task definition id ([BARC-012](BARC-012.md));
   - `Plan` revisions (`TaskPlan` with revision number, summary, scope paths, validation strategy, acceptance
     criteria, estimated cost) — entering `Planned` requires a plan;
   - `AuthorizationRecord` (actor, plan revision, snapshot id, budget reservation reference, policy rule id when
     actor is `Policy`, timestamp) — entering `Authorized` requires one bound to the *current* plan revision;
   - `Attempts` (`TaskAttempt` with number, start/end, outcome, change-set digest, validation summary reference);
     entering `Executing` starts a new attempt; `retry.max_attempts` is enforced by the caller via
     `AttemptCount`;
   - `RiskHistory`: risk may be raised at any time by any actor with a reason; lowering requires a `Human` actor.
     Raising risk above the authorization's level while `Authorized` moves the task to `Planned`
     (authorization invalidated) with reason recorded.
2. Re-planning (new plan revision) invalidates any existing authorization.
3. Add `TaskSnapshot` rehydration: `EngineeringTask.Rehydrate(...)` from persisted data validates history
   consistency (each transition's `From` equals previous `To`) and throws on corruption.
4. Keep the aggregate free of I/O and clocks (timestamps passed in or via `TimeProvider`).

## Relevant components

- `Barc.Core.Tasks` (`EngineeringTask`, new `TaskPlan`, `AuthorizationRecord`, `TaskAttempt`, `TaskOrigin`).
- Consumed by [BARC-022](BARC-022.md), [BARC-066](BARC-066.md), [BARC-067](BARC-067.md), [BARC-086](BARC-086.md).

## Proposed approach

Introduce intent-revealing methods (`Plan(...)`, `Authorize(...)`, `StartAttempt(...)`, `CompleteAttempt(...)`,
`RaiseRisk(...)`) that call `TransitionTo` internally; keep `TransitionTo` for generic transitions that need no
extra data (e.g. `Deferred`).

## Expected artifacts

- New domain types and expanded `EngineeringTaskTests`.

## Acceptance criteria

- [x] `Planned` cannot be entered without a plan; `Authorized` cannot be entered without an authorization bound to
      the current plan revision.
- [x] A new plan revision while `Authorized` returns the task to `Planned` and records why.
- [x] Lowering risk by a non-human actor throws; raising risk above authorized level invalidates authorization.
- [x] Each `Executing` entry creates exactly one attempt with an incrementing number.
- [x] Rehydration rejects inconsistent histories.
- [x] All existing lifecycle tests still pass.

## Required tests

- Unit tests per invariant; rehydration round-trip; corruption detection (gap, wrong `From`, terminal then more).

## Implementation notes

- **Event-sourced aggregate.** Every change is a `TaskEvent`; one `Apply` method validates and mutates. Live
  operations and `Rehydrate` share that method, so a persisted history is accepted only if replaying it satisfies
  every invariant. `TaskSnapshot` = creation data + ordered events, which is what BARC-022 will persist.
- **Lifecycle change:** added the edge `Authorized → Planned` (plan revised or risk raised). The requirements need
  it and it matches ADR-0010's rule that a new attempt needs fresh authorization. Updated in `TaskLifecycle` and
  `docs/architecture/task-lifecycle.md`.
- **Stricter than specified.**
  - `TransitionTo` refuses `Authorized`, `Executing`, `Validating` and `Review`; only the dedicated operations
    enter them.
  - `StartAttempt` must name the authorized snapshot.
  - Policy authorizations must name their rule, and human ones must not.
  - Any departure from the authorized → review band clears the current authorization.
- **Exceptions:** lifecycle violations stay `InvalidTaskTransitionException`; other rule violations raise
  `TaskInvariantViolationException`; replay failures raise `CorruptTaskHistoryException` with the event index.

## Security considerations

Authorization binding to plan revision and snapshot prevents "authorize a harmless plan, execute a different one".
The aggregate is the last line of defense if orchestration code is buggy.

## Documentation updates

- `docs/architecture/task-lifecycle.md` — plans, attempts, authorization records, risk changes.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-003](BARC-003.md) — Core domain skeleton: task lifecycle state machine and finding model
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
