---
id: BARC-063
title: "Finding evaluation: benefit, cost, confidence and urgency scoring"
milestone: M6
priority: high
status: planned
dependencies: [BARC-060, BARC-042]
optional_dependencies: []
complexity: medium
risk: medium
---

# BARC-063: Finding evaluation: benefit, cost, confidence and urgency scoring

Milestone: [M6 — Discovery and Planning](../roadmap.md#m6)

## Problem statement

Prioritization needs comparable estimates of benefit, cost, confidence and urgency. Model-provided estimates are
uncalibrated; deterministic rules alone are coarse. The evaluation must be explainable.

## Objective

Compute an evaluation record per finding/task with explicit inputs and provenance for each dimension.

## Detailed implementation requirements

1. Evaluation fields: benefit (ordinal 1–5 with rationale), estimated cost (`Money`, `Estimated`, from complexity
   class × token profile per activity × price table [BARC-042](BARC-042.md); unknown price ⇒ cost unknown ⇒
   not selectable), confidence (`ConfidenceLevel`), urgency (1–5: security/CI failure high, debt low).
2. Rule table per category supplies defaults; analyzer/AI suggestions can adjust benefit within ±1 and must
   cite a reason; confidence comes from evidence kinds, not from model self-assessment.
3. Token profiles (expected input/output tokens per complexity class) are central policy data with defaults
   documented, refined later from measured outcomes ([BARC-097](BARC-097.md)).
4. Evaluation transitions a task `Discovered → Evaluated` with actor `System` and reason summarizing scores.
5. Every evaluation stores the rule table version and price table version used.

## Relevant components

- `src/Barc.Core/Planning/Evaluation*.cs`.

## Proposed approach

Pure function with table-driven configuration; no model calls in this task.

## Expected artifacts

- Evaluator, default rule table, profiles, tests.

## Acceptance criteria

- [ ] Unknown price yields `cost: unknown` and the task is marked not selectable.
- [ ] Model-suggested benefit outside ±1 of the rule default is clamped and logged.
- [ ] Identical inputs produce identical evaluations.

## Required tests

- Table-driven evaluation per category; clamping; unknown price; version stamping.

## Security considerations

Prevents repository content from inflating priority of its own suggestions beyond bounded adjustments.

## Documentation updates

- `docs/architecture/discovery-and-planning.md` — evaluation.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-060](BARC-060.md) — Finding intake: normalization, evidence verification and deduplication
  - [BARC-042](BARC-042.md) — Operator price table: versioned, effective-dated, never hardcoded
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.

