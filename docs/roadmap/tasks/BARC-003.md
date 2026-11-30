---
id: BARC-003
title: "Core domain skeleton: task lifecycle state machine and finding model"
milestone: M0
priority: high
status: done
dependencies: [BARC-002]
optional_dependencies: []
complexity: medium
risk: low
---

# BARC-003: Core domain skeleton: task lifecycle state machine and finding model

Milestone: [M0 — Project Foundation](../roadmap.md#m0)

## Problem statement

Autonomous discovery must be separated from authorization, and task history must be auditable. These rules are only reliable if the domain model enforces them.

## Objective

Implement the core domain skeleton: task lifecycle with actor rules, finding model and supporting value types.

## Detailed implementation requirements

1. `TaskState`, `TaskLifecycle` (transition table, terminal states, actor permissions), `TaskTransition`, `EngineeringTask` (validated transitions, mandatory reason, history), `InvalidTaskTransitionException`.
2. Only `Human`/`Policy` may authorize; `Policy` may not authorize `High`/`Critical`; only `Human`/`External` may complete.
3. `Finding`, `Evidence`, `SourceReference`, `FindingCategory` (kebab-case, well-known values), `FindingFingerprint` (format only).
4. `RiskLevel`, `ConfidenceLevel`, `ComplexityLevel`, `Actor`; `Money` and `CostKind`; provider taxonomy enums; `KebabCase` helper.
5. No third-party dependencies in `Barc.Core`.

## Relevant components

`src/Barc.Core` — `Domain/`, `Tasks/`, `Findings/`, `Budget/`, `Providers/`, `Text/`.

## Proposed approach

Immutable records and value types; the lifecycle table is a frozen dictionary and the single source of truth ([ADR-0010](../../decisions/0010-task-lifecycle-state-machine.md)).

## Expected artifacts

- `src/Barc.Core/**`
- `tests/Barc.Core.Tests/**`

## Acceptance criteria

- [x] Every state is in the table; terminal states are exactly Completed/Rejected/Superseded.
- [x] A terminal state is reachable from every state.
- [x] Agents cannot authorize; policy cannot authorize high/critical; agents cannot complete.
- [x] Retry paths return to Planned.

## Required tests

- `TaskLifecycleTests`, `EngineeringTaskTests`, `FindingValueTests`, `MoneyTests`, `KebabCaseTests` (81 tests, passing).

## Security considerations

The actor rules are security invariants; changing them requires a superseding ADR.

## Documentation updates

- `docs/architecture/task-lifecycle.md`

## Dependencies

- **Blocking** (must be done first):
  - [BARC-002](BARC-002.md) — .NET solution, shared build settings, analyzers and central package management
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
- Fingerprint *algorithm* deliberately deferred to BARC-020; aggregate completion to BARC-021.
