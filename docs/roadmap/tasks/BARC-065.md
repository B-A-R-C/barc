---
id: BARC-065
title: "Deterministic prioritization and selection under budget"
milestone: M6
priority: high
status: planned
dependencies: [BARC-063, BARC-064, BARC-044]
optional_dependencies: []
complexity: medium
risk: medium
---

# BARC-065: Deterministic prioritization and selection under budget

Milestone: [M6 — Discovery and Planning](../roadmap.md#m6)

## Problem statement

With limited budget, BARC must choose which evaluated tasks to plan and execute. The choice must be
deterministic, explainable and resistant to manipulation.

## Objective

Implement deterministic prioritization and selection of tasks under budget and policy gates.

## Detailed implementation requirements

1. Gates (must all pass): cost known; confidence ≥ `min_confidence`; not suppressed; dependencies completed;
   risk within what can be authorized now or flagged for human approval; open proposals < `max_open`; estimated
   cost fits available budget for the work class ([BARC-044](BARC-044.md)).
2. Score: `(benefit × confidenceWeight × urgency) / (estimatedCost × riskWeight)`; weights from central policy;
   ties broken by fingerprint ordinal comparison.
3. Selection: greedy by score until the run's planning budget is allocated; never lowers the minimum value
   threshold because budget remains.
4. Output: ordered selection plus a rejection list with gate reasons, both in the run report.
5. Dependencies among tasks: topological order respected; a task blocked by an unfinished dependency is skipped.

## Relevant components

- `src/Barc.Core/Planning/Prioritizer.cs`.

## Proposed approach

Pure function; budget availability passed in as a snapshot (actual reservations happen later at call time).

## Expected artifacts

- Prioritizer, explanation model, tests.

## Acceptance criteria

- [ ] Same inputs ⇒ same order, including ties.
- [ ] Remaining budget never causes selection of tasks below the value threshold.
- [ ] Each unselected task has at least one gate reason.

## Required tests

- Gate matrix, tie-breaking, dependency ordering, threshold invariance under budget changes (property test).

## Security considerations

Determinism and explicit gates prevent content-driven priority manipulation and "spend because we can".

## Documentation updates

- `docs/architecture/discovery-and-planning.md` — prioritization.
- `docs/architecture/budget.md` — budget-aware selection.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-063](BARC-063.md) — Finding evaluation: benefit, cost, confidence and urgency scoring
  - [BARC-064](BARC-064.md) — Rule-based risk classifier (AI may raise, never lower, risk)
  - [BARC-044](BARC-044.md) — Hierarchical budget scopes and period accounting
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.

