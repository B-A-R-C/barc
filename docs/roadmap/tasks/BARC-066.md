---
id: BARC-066
title: "Planner: bounded implementation plans with validation strategy"
milestone: M6
priority: high
status: planned
dependencies: [BARC-021, BARC-058, BARC-065]
optional_dependencies: []
complexity: large
risk: medium
---

# BARC-066: Planner: bounded implementation plans with validation strategy

Milestone: [M6 — Discovery and Planning](../roadmap.md#m6)

## Problem statement

Authorization must be granted for a concrete, bounded plan, not for a vague finding. Execution needs explicit
scope (files, approach) and validation criteria to compare against.

## Objective

Generate implementation plans for selected tasks: scope, intended files, approach, validation strategy and
acceptance criteria, validated against policy before the task becomes `Planned`.

## Detailed implementation requirements

1. Plan schema: summary, intended changes (paths + description), out-of-scope statement, validation steps
   (references to configured command names), acceptance criteria (machine-checkable where possible: e.g.
   "test X added and passes", "benchmark Y improves ≥ 5%"), estimated tokens, rollback note.
2. Generated through the gateway with the `planning` activity and structured output ([BARC-058](BARC-058.md)).
3. Policy validation: all intended paths are writable under effective policy; validation steps exist in
   `validation.required/optional`; plan size within limits (max files, max estimated lines). Violations ⇒ plan
   rejected (task `Deferred` with reason), not silently trimmed.
4. Risk re-classified with planned paths ([BARC-064](BARC-064.md)).
5. Plans are versioned and immutable; a changed plan is a new version requiring new authorization.
6. Plan hash is stored on the task; authorization ([BARC-067](BARC-067.md)) binds to that hash.

## Relevant components

- `src/Barc.Core/Planning/Planner.cs`, plan schema, task aggregate ([BARC-021](BARC-021.md)).

## Proposed approach

Model proposes, deterministic validation disposes. Golden tests with the scripted provider.

## Expected artifacts

- Planner, plan schema `schemas/barc-plan.v1.schema.json`, tests.

## Acceptance criteria

- [ ] A plan touching a forbidden or protected path is rejected with reason.
- [ ] A plan referencing an undefined validation command is rejected.
- [ ] Plan hash changes when any field changes; authorization bound to the old hash no longer applies.

## Required tests

- Golden planning flows; policy violations; versioning and hashing.

## Security considerations

The plan defines what authorization covers; binding authorization to a hash prevents scope creep after approval.

## Documentation updates

- `docs/architecture/discovery-and-planning.md` — planning.
- `docs/architecture/task-lifecycle.md` — plan versions and re-authorization.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-021](BARC-021.md) — Task aggregate completion: plans, attempts, authorization records and risk changes
  - [BARC-058](BARC-058.md) — Structured output enforcement and validation of model responses
  - [BARC-065](BARC-065.md) — Deterministic prioritization and selection under budget
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.

