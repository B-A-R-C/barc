# ADR-0010: Explicit task lifecycle state machine with actor separation

- Status: Accepted
- Date: 2026-11-30

## Context

Autonomous discovery must be separated from authorization to execute. Tasks must be auditable and recoverable,
and retries must not silently bypass authorization.

## Decision

1. Tasks follow the explicit state machine defined in `Barc.Core.Tasks.TaskLifecycle` and documented in
   [docs/architecture/task-lifecycle.md](../architecture/task-lifecycle.md). The transition table in code is the
   single source of truth and is covered by tests.
2. Every transition records actor, reason and timestamp; transitions are persisted to the audit log (BARC-023).
3. **Actor rules** are part of the lifecycle, not of callers:
   - only `Human` or `Policy` actors may authorize; `Policy` may not authorize `High` or `Critical` risk;
   - only `Human` or `External` (platform events such as a merge performed by a human) may complete a task;
   - agents can discover, plan and execute, but never authorize or accept.
4. Leaving `Failed`, `Blocked` or `Review` (changes requested) for another attempt returns the task to `Planned`,
   so every execution requires a fresh authorization against the current plan, budget and repository state.
5. `Completed`, `Rejected` and `Superseded` are terminal. Rejection records the finding fingerprints so the same
   proposal is not repeated (BARC-061).

## Consequences

- Invalid states are unrepresentable through the public API; audit history is complete by construction.
- Some flows need an extra step (re-authorization after changes requested), which is intentional.

## Alternatives considered

- **Free-form status field:** simple, but makes invariants unenforceable.
- **Workflow engine dependency:** unnecessary for a single, well-defined state machine.
