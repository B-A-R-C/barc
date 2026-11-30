---
id: BARC-068
title: "Churn and loop prevention"
milestone: M6
priority: high
status: planned
dependencies: [BARC-061, BARC-065]
optional_dependencies: []
complexity: medium
risk: medium
---

# BARC-068: Churn and loop prevention

Milestone: [M6 — Discovery and Planning](../roadmap.md#m6)

## Problem statement

An autonomous optimizer can loop: re-proposing variants of rejected changes, repeatedly reformatting the same
files, or "improving" its own previous improvements. This wastes budget and reviewer attention.

## Objective

Implement churn and loop prevention rules consulted by selection and execution.

## Detailed implementation requirements

1. Cooldown: suppressed fingerprints ([BARC-061](BARC-061.md)) are excluded.
2. File churn guard: a file changed by a BARC proposal (open or merged) in the last N days (central policy,
   default 14) cannot be targeted again by the same category.
3. Self-improvement guard: findings whose evidence is code introduced by a BARC commit within N days require
   human approval regardless of risk.
4. Similarity guard: a new finding whose normalized location set and category match a rejected one within the
   cooldown is treated as the same proposal (logged as `near-duplicate`).
5. Rate guard: at most K proposals per category per week (central policy).
6. Value threshold: minimum score from [BARC-065](BARC-065.md) is fixed by policy, never adjusted by available budget.
7. Each guard emits a reason recorded in the run report and metrics ([BARC-097](BARC-097.md)).

## Relevant components

- `src/Barc.Core/Planning/ChurnGuards.cs`; data from state store and reconciliation (M8).

## Proposed approach

Guards as composable predicates evaluated in selection; data sources abstracted so tests use fixtures.

## Expected artifacts

- Guard implementations, policy fields, tests.

## Acceptance criteria

- [ ] A task targeting a file BARC changed 3 days ago for the same category is not selected.
- [ ] A near-duplicate of a rejected finding is not selected and is reported.
- [ ] Weekly category rate limit enforced with fake clock.

## Required tests

- Each guard in isolation and combined; boundary days.

## Security considerations

Reduces budget waste and reviewer fatigue that attackers could exploit to hide malicious changes among noise.

## Documentation updates

- `docs/architecture/discovery-and-planning.md` — loop prevention.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-061](BARC-061.md) — Suppression memory: rejected fingerprints, cooldowns and maintainer suppressions
  - [BARC-065](BARC-065.md) — Deterministic prioritization and selection under budget
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.

