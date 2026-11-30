---
id: BARC-044
title: "Hierarchical budget scopes and period accounting"
milestone: M4
priority: critical
status: done
dependencies: [BARC-043, BARC-014]
optional_dependencies: []
complexity: medium
risk: high
---

# BARC-044: Hierarchical budget scopes and period accounting

Milestone: [M4 — Budget and Cost Accounting](../roadmap.md#m4)

## Problem statement

Limits exist at several levels — task, run, day, month, provider, repository and optionally organization — and
come from two sources: repository configuration and central policy. The ledger ([BARC-043](BARC-043.md)) needs a
precise list of scopes and effective limits for every reservation.

## Objective

Compute, for any planned provider call, the full set of applicable budget scopes with their effective limits and
period boundaries, and enforce that a reservation must fit all of them.

## Detailed implementation requirements

1. `BudgetScope` value: kind (`Task`, `Run`, `Day`, `Month`, `Provider`, `Repository`, `Organization`), key
   (e.g. task id, `2026-12` for month, provider id) and period.
2. Periods are UTC: day = `[00:00, 24:00)` UTC; month = calendar month UTC. Document that local time zones are
   not used.
3. Effective limit per scope = minimum of central policy and repository configuration (ADR-0006, via the
   effective policy from [BARC-014](BARC-014.md)). A scope with **no** limit in either layer means zero spend
   permitted for providers that are enabled — except `Organization`, which only applies if central policy
   defines it.
4. `reserve_fraction`: for `Day` and `Month` scopes, proactive work (discovery, scheduled tasks) may use only
   `limit × (1 − reserve_fraction)`; reactive work (event triggers) may use the full limit.
5. Token limits (`budget.tokens.per_task/per_run`) are enforced as parallel non-monetary scopes using the same
   reservation mechanism with a token unit.
6. `BudgetPlanner.ScopesFor(context)` returns the scopes for a call given run, task, provider, repository and
   work class (proactive/reactive).
7. Denials name the exact scope and remaining amount for reports.

## Relevant components

- `src/Barc.Core/Budget/BudgetScope.cs`, `BudgetPlanner.cs`, `WorkClass.cs`.
- Uses `Barc.Configuration.Model.BudgetSettings` and the effective policy model.

## Proposed approach

Keep scope derivation a pure function (easy to test exhaustively); the ledger remains the only stateful part.
Generalize the ledger amount to a `BudgetQuantity` (money or tokens) only if needed; otherwise keep tokens in a
separate ledger table with identical semantics.

## Expected artifacts

- Scope and planner types, tests for period boundaries and limit intersection.
- Update to `IBudgetLedger` request type to accept a scope list with limits.

## Acceptance criteria

- [x] A call at `2026-12-31T23:59:59Z` and one at `2027-01-01T00:00:00Z` fall into different day and month scopes.
- [x] Effective limit equals the minimum of the two layers in every combination (table-driven test).
- [x] With an enabled provider and no per-run limit configured anywhere, a reservation is denied (fail closed).
- [x] Proactive work is denied once usage exceeds `limit × (1 − reserve_fraction)`; reactive work still succeeds.
- [x] Token-limit exhaustion denies a reservation independently of money limits.

## Required tests

- Table-driven intersection tests (repo only, central only, both, neither).
- UTC boundary tests, including leap day and month length.
- Reserve fraction proactive/reactive split.
- Organization scope present only when central policy defines it.

## Implementation notes

- **Layering.** `BudgetPlanner` and `BudgetGate` live in `Barc.Core.Budget` and take a Core `BudgetLimits` record;
  `EffectivePolicy.ToBudgetLimits()` in `Barc.Configuration` bridges from the effective policy (BARC-014), because
  Core may not reference Configuration. The minimum-of-layers rule and "unset everywhere = 0" are therefore
  BARC-014's, tested again here end to end.
- **Scope kinds.** `Task`, `Run`, `Day`, `Month` (the per-repository scopes: day and month keys are
  `repository:<owner/name>/…`), plus `Provider` and `Organization`. Schema v1 originally had no provider-level or
  organization-wide limit keys (central `budget.limits` are per-repository caps), so the first iteration planned only
  the per-repository kinds.
- **Provider and organization scopes (follow-up, done).** Additive, optional central-policy keys
  `providers[].budget.limits.{daily,monthly}` and `organization.budget.limits.{daily,monthly}`; no `schema_version`
  bump, because unset keeps the earlier behavior and the canonical content hash of policies that do not use them is
  unchanged (written only when set; pinned by a test). `BudgetContext` gained `ProviderId`. The planner adds
  `provider:<id>/day:…`/`month:…` for the called provider and `organization:<id>/day:…`/`month:…` only for periods
  central policy sets; `PlannedScope.Period` tells day from month. Shared totals are central-only (no repository or
  override layer can lower a total other repositories share), carry `Central:` provenance in the effective policy,
  and are not zero when unset (the per-repository scopes remain the fail-closed ones). `organization.budget` requires
  `organization.id` (`POL0101`); day/month limits above an organization total are `POL0112`. The reserve fraction
  applies to every day and month scope. Organization totals aggregate only within one ledger (state store).
- **Tokens without changing the ledger.** Token scopes use the same ledger engine with the unit `XTK`; units are
  never mixed or converted. `BudgetGate` releases the money reservation if tokens are denied.
- **Rounding.** The proactive share of day and month limits is rounded down, so the reserve is never undercut.
- `IBudgetLedger` needed no change: `ReservationRequest` already carries a list of scopes with limits.

## Security considerations

Repository configuration must never raise a limit above central policy; the intersection is tested
exhaustively. Using UTC avoids double budgets around DST transitions.

## Documentation updates

- `docs/architecture/budget.md` — scopes, periods, reserve fraction.
- `docs/operations/configuration-reference.md` — `budget.*` semantics (clarify "unset means zero").

## Dependencies

- **Blocking** (must be done first):
  - [BARC-043](BARC-043.md) — Budget ledger with reservations, fail-closed
  - [BARC-014](BARC-014.md) — Effective policy computation: restrictive merge of central policy and repository configuration
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.

