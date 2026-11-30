---
id: BARC-094
title: "Expiring promotional credit strategy (pull-forward of pre-approved work only)"
milestone: M9
priority: low
status: planned
dependencies: [BARC-045, BARC-093]
optional_dependencies: []
complexity: small
risk: medium
---

# BARC-094: Expiring promotional credit strategy (pull-forward of pre-approved work only)

Milestone: [M9 — Autonomous Operation and Budget-Aware Scheduling](../roadmap.md#m9)

## Problem statement

Operators sometimes hold promotional or prepaid credits that expire. Unused credits are lost, which creates a
temptation to "use them up". An autonomous system that invents work to consume credits wastes reviewer time and
erodes trust; ADR-0011 forbids creating work to consume budget.

## Objective

When operator-declared credits ([BARC-045](BARC-045.md)) are close to expiry, allow the scheduler to *pull forward*
work that already qualifies under normal thresholds and authorization — and nothing else.

## Detailed implementation requirements

1. Credit expiry information comes only from operator-declared funding sources (amount, currency, provider,
   billing model, expiry timestamp). BARC never queries or claims a credit balance unless a documented,
   verified integration exists; reports label declared balances as `declared`.
2. Strategy activates when a funding source expires within `credit_pull_forward_window` (central policy;
   default disabled).
3. Eligible tasks must already be: above the normal value threshold, at or above `min_confidence`, within the risk
   ceiling, and either `Authorized` or authorizable by policy under the same rules as any other run. No threshold
   is relaxed.
4. Pull-forward may only change *ordering and timing* (e.g. run eligible backlog in today's run instead of a later
   one). It may not: create findings, run extra discovery passes, raise `max_findings_per_run`, raise
   `pull_requests.max_open`, or bypass cooldowns and churn guards.
5. Credits are only applied to usage whose billing model matches the funding source (API credits never offset
   subscription usage, and vice versa).
6. If no eligible backlog exists, report "credits expiring unused: X (declared)" — explicitly a non-action.
7. Record in the run report which tasks were pulled forward and why.

## Relevant components

- `Barc.Core.Scheduling.CreditStrategy` (new); scheduler (BARC-093); funding sources (BARC-045).

## Proposed approach

Implement as an ordering modifier applied after normal gating: it can only reorder a list that the normal pipeline
produced. Make this structural — the strategy receives an already filtered, immutable candidate list and returns a
permutation plus timing hints.

## Expected artifacts

- `src/Barc.Core/Scheduling/CreditStrategy.cs`, tests, central policy key `credit_pull_forward_window`.

## Acceptance criteria

- [ ] Property test: the output set of tasks is always a subset (in practice a permutation) of the input set.
- [ ] With expiring credits and an empty eligible backlog, no provider calls are made beyond normal run behavior.
- [ ] Credits of billing model A are never applied to usage of billing model B.
- [ ] Reports label credit balances as `declared` and never as remaining provider balance.
- [ ] Strategy is disabled unless central policy enables it.

## Required tests

- Permutation property test over randomized candidate lists.
- Threshold invariance: changing credit amounts never changes which tasks pass gating.
- Mismatched billing model test.

## Security considerations

- Prevents budget-exhaustion amplification: credit availability is not a signal of value.
- Declared expiry data is operator input in central policy, never repository content.

## Documentation updates

- `docs/architecture/budget.md` (credit strategy, explicit non-goals).
- `docs/operations/configuration-reference.md` (central policy key).

## Dependencies

- **Blocking** (must be done first):
  - [BARC-045](BARC-045.md) — Funding sources and operator-declared promotional credits
  - [BARC-093](BARC-093.md) — Budget-aware scheduler with reserves
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
- Documentation states plainly that BARC never creates work to consume credits.
