---
id: BARC-093
title: "Budget-aware scheduler with reserves"
milestone: M9
priority: high
status: planned
dependencies: [BARC-045, BARC-046, BARC-065, BARC-090]
optional_dependencies: []
complexity: medium
risk: medium
---

# BARC-093: Budget-aware scheduler with reserves

Milestone: [M9 — Autonomous Operation and Budget-Aware Scheduling](../roadmap.md#m9)

## Problem statement

Prioritization ([BARC-065](BARC-065.md)) ranks candidate tasks, and the ledger ([BARC-044](BARC-044.md)) enforces
limits per call. What is missing is a scheduler that decides, per run, *which* authorized or authorizable tasks to
start given remaining budget per scope, the reserve for reactive work and the run's time limits — so that a run
neither starves reactive work nor starts tasks it cannot afford to finish.

## Objective

Select a deterministic, budget-feasible set of tasks for each run, respecting reserves, per-scope remaining budget,
concurrency and wall-clock limits.

## Detailed implementation requirements

1. Input: prioritized candidates with cost estimates (point estimate and upper bound), remaining budget per scope
   (task/run/day/month/provider/repo/org), `budget.reserve_fraction`, run type, run timeout, concurrency.
2. Non-reactive runs may only use `available = remaining − reserve`, where `reserve = reserve_fraction × period limit`
   for each period scope; reactive runs may use the reserve.
3. Admission rule: a task is admitted only if its *upper-bound* estimate fits every applicable scope after already
   admitted tasks are subtracted (greedy in priority order; deterministic tie-break by fingerprint).
4. Tasks not admitted get a recorded reason: `insufficient-budget:<scope>`, `insufficient-time`, `concurrency`.
   They stay in their current state (no state change) and are reconsidered next run.
5. Time feasibility: sum of estimated durations of admitted serial tasks ≤ remaining run time × 0.8 safety factor.
6. The scheduler never lowers value or confidence thresholds to fill unused budget; unused budget is reported, not spent.
7. Admission is advisory to the ledger: actual calls still reserve; a reservation failure mid-task blocks the task
   (`Blocked`, reason `budget-exhausted`).
8. Emit a scheduling decision record in the run report: admitted, deferred and reasons.

## Relevant components

- `Barc.Core.Scheduling` (new): `BudgetAwareScheduler`, `SchedulingDecision`.
- Budget ledger and scopes (BARC-043/044), funding sources (BARC-045), orchestrator (BARC-090).

## Proposed approach

Pure function `Schedule(candidates, budgetSnapshot, limits) → SchedulingDecision` over an immutable budget snapshot
read once per run; greedy knapsack in priority order is sufficient and explainable (optimal knapsack is not worth
the opacity).

## Expected artifacts

- `src/Barc.Core/Scheduling/*.cs`, tests, run-report section schema update.

## Acceptance criteria

- [ ] Non-reactive runs never admit tasks that would consume the reserve; reactive runs may (two tests).
- [ ] Admission uses upper-bound estimates; a task whose upper bound exceeds any scope is never admitted.
- [ ] Same inputs produce the identical decision (determinism test with shuffled input order).
- [ ] Every non-admitted task has exactly one recorded reason.
- [ ] With ample budget and no candidates above threshold, zero tasks are admitted and unused budget is reported.

## Required tests

- Multi-scope constraint where the monthly scope, not the run scope, is binding.
- Tasks with missing cost estimates are never admitted (fail-closed).
- Time-feasibility cutoff test.

## Security considerations

- Budget snapshot is read from the trusted store; cost estimates from model output are capped by the
  operator-defined maximum per task so a manipulated estimate cannot claim the whole budget.

## Documentation updates

- `docs/architecture/budget.md` (scheduling and reserves).
- `docs/architecture/discovery-and-planning.md` (relationship to prioritization).

## Dependencies

- **Blocking** (must be done first):
  - [BARC-045](BARC-045.md) — Funding sources and operator-declared promotional credits
  - [BARC-046](BARC-046.md) — Execution governor: wall-clock, token and concurrency limits
  - [BARC-065](BARC-065.md) — Deterministic prioritization and selection under budget
  - [BARC-090](BARC-090.md) — Run orchestrator: end-to-end pipeline with checkpoints and resume
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
- Scheduling decisions appear in the JSON and Markdown run reports.
