# Task lifecycle

> **Status:** Implemented: the state machine and actor rules (0.1), and the complete task aggregate — plans,
> authorization records, attempts, risk changes and event replay ([BARC-021](../roadmap/tasks/BARC-021.md)), all in
> memory in `Barc.Core.Tasks`. Planned: persistence and the audit log ([BARC-022](../roadmap/tasks/BARC-022.md),
> [BARC-023](../roadmap/tasks/BARC-023.md)).

Decision: [ADR-0010](../decisions/0010-task-lifecycle-state-machine.md). The transition table in
[`TaskLifecycle.cs`](../../src/Barc.Core/Tasks/TaskLifecycle.cs) is the single source of truth; this diagram mirrors it
and the test suite verifies the invariants listed below.

## 1. States and transitions

```mermaid
stateDiagram-v2
  [*] --> Discovered
  Discovered --> Evaluated
  Evaluated --> Planned
  Planned --> Authorized : Human or Policy only
  Authorized --> Executing
  Executing --> Validating
  Validating --> Review
  Review --> Completed : Human or External only
  Completed --> [*]

  Discovered --> Deferred
  Evaluated --> Deferred
  Planned --> Deferred
  Authorized --> Deferred
  Deferred --> Evaluated : re-examined against current state

  Planned --> Blocked
  Authorized --> Blocked
  Executing --> Blocked
  Validating --> Blocked
  Blocked --> Planned : unblocked (re-authorization needed)

  Executing --> Failed
  Validating --> Failed
  Failed --> Planned : retry within policy

  Review --> Planned : changes requested
  Authorized --> Planned : plan revised or risk raised (authorization invalidated)

  Discovered --> Rejected
  Evaluated --> Rejected
  Planned --> Rejected
  Authorized --> Rejected
  Review --> Rejected
  Deferred --> Rejected
  Blocked --> Rejected
  Failed --> Rejected
  Rejected --> [*]

  Discovered --> Superseded
  Evaluated --> Superseded
  Planned --> Superseded
  Authorized --> Superseded
  Review --> Superseded
  Deferred --> Superseded
  Blocked --> Superseded
  Failed --> Superseded
  Superseded --> [*]
```

| State | Meaning | Typical actor |
|---|---|---|
| Discovered | Created from findings or an explicit task definition | System |
| Evaluated | Benefit, cost, risk and confidence assessed | System |
| Planned | Bounded plan with scope, files, validation strategy and acceptance criteria | System / Agent |
| Authorized | Execution of *this plan* approved | **Human or Policy** |
| Executing | An attempt is producing a change set in an isolated workspace | System |
| Validating | Deterministic checks running on the change set | System |
| Review | Validated proposal awaiting review — an open draft PR, or a local patch awaiting human inspection (`barc execute`) | System |
| Completed | Accepted, e.g. merged by a human | **Human or External** |
| Rejected | Declined at any stage; fingerprints remembered | Human / Policy / System |
| Deferred | Postponed; must be re-evaluated before continuing | Any |
| Blocked | Waiting for an external condition (dependency, budget, conflict, lock) | System |
| Failed | Execution or validation attempt failed | System |
| Superseded | Replaced by another task or obsoleted by repository changes | System / Human |

## 2. Invariants (all covered by tests)

1. Every state appears in the transition table; exactly `Completed`, `Rejected` and `Superseded` are terminal.
2. A terminal state is reachable from every state (no dead ends).
3. Only `Authorized` leads to `Executing`; only `Validating` leads to `Review`.
4. `Failed`, `Blocked` and `Review` can only return to `Planned`, never directly to `Authorized` or `Executing`:
   every new attempt needs a fresh authorization against the current plan, budget and repository state.
   `Authorized` also returns to `Planned` when the plan is revised or the risk is raised.
5. Only `Human` and `Policy` actors may authorize; `Policy` may not authorize `High` or `Critical` risk tasks.
6. Only `Human` and `External` actors (a platform reporting a human merge) may complete a task. Agents never may.
7. Every transition records actor, reason and timestamp; a reason is mandatory.
8. A rejected transition leaves the task unchanged.

## 3. The task aggregate

`EngineeringTask` enforces every rule below itself, so a bug in orchestration code cannot bypass them.

| Element | Type | Rule |
|---|---|---|
| Origin | `TaskOrigin` | One or more finding fingerprints, or an explicit task definition id ([BARC-012](../roadmap/tasks/BARC-012.md)). |
| Plan revisions | `TaskPlan` (revision, summary, scope patterns, validation strategy, acceptance criteria, estimated cost) | `Planned` cannot be entered without a plan. Each `Plan(...)` creates revision *n + 1*; scope and acceptance criteria are mandatory. A new revision invalidates any authorization. |
| Authorizations | `AuthorizationRecord` (actor, plan revision, snapshot id, risk at the time, budget reservation, policy rule, reason) | `Authorized` requires one for the **current** plan revision. Humans may authorize any risk; a policy must name its rule and may not authorize `High`/`Critical`. |
| Attempts | `TaskAttempt` (number, plan revision, snapshot, start/end, outcome, change-set digest, validation reference) | Each entry into `Executing` starts exactly one attempt, numbered from 1, **against the authorized snapshot only**. Reaching `Review`, `Failed` or `Blocked` closes it as `Proposed`, `Failed` or `Blocked`. Callers enforce `retry.max_attempts` with `AttemptCount`. |
| Risk history | `RiskChange` | Anyone may raise risk with a reason; lowering requires a human. Raising risk while `Authorized` returns the task to `Planned`. |

Only dedicated operations enter the states that need data: `Authorize` → `Authorized`, `StartAttempt` →
`Executing`, `CompleteExecution` → `Validating`, `RecordValidation` → `Review` or `Failed`. The generic
`TransitionTo` refuses those targets, so "authorize a harmless plan, execute a different one" cannot be expressed:
authorization is bound to a plan revision and a repository snapshot, and execution is bound to the authorization.

An authorization lapses when the task leaves the authorized → executing → validating → review band for any other
state, which is why every retry requires a fresh one.

### Events and rehydration

Every change is an immutable `TaskEvent` (`TaskPlanned`, `TaskAuthorized`, `TaskAttemptStarted`,
`TaskExecutionCompleted`, `TaskValidationRecorded`, `TaskRiskChanged`, `TaskTransitionRequested`). One method validates
and applies events, both for live changes and for `EngineeringTask.Rehydrate(TaskSnapshot)`. A persisted history is
therefore only accepted if replaying it satisfies every rule above. Gaps, reordering, forged authorizations and
events after a terminal state raise `CorruptTaskHistoryException`, which names the offending event index. The
aggregate performs no I/O and reads no clock: timestamps are part of the events.

## 4. Recovery

Transitions are persisted before side effects that depend on them (write-ahead), so a crashed run can resume:
a task found in `Executing` without a live attempt is moved to `Failed` with reason "attempt abandoned" and
follows retry policy; tasks in `Review` are reconciled with the platform
([persistence-and-recovery.md](persistence-and-recovery.md)).

## 5. Relationship to findings

A finding is an observation; a task is a decision to consider work. One task may address several findings with
compatible scope; a finding is linked to at most one active task at a time, enforced by fingerprint
([discovery-and-planning.md](discovery-and-planning.md)).
