---
id: BARC-045
title: "Funding sources and operator-declared promotional credits"
milestone: M4
priority: medium
status: planned
dependencies: [BARC-044]
optional_dependencies: []
complexity: medium
risk: medium
---

# BARC-045: Funding sources and operator-declared promotional credits

Milestone: [M4 — Budget and Cost Accounting](../roadmap.md#m4)

## Problem statement

Operators may hold promotional credits or prepaid balances with expiry dates. BARC cannot query most balances
through documented APIs, and different allowances (API credits vs. subscriptions) are not interchangeable
(ADR-0007). Yet operators want reports and scheduling to consider which funding covers which usage.

## Objective

Model operator-declared funding sources (including expiring promotional credits) as information attached to
providers and billing models, without ever claiming knowledge of real balances.

## Detailed implementation requirements

1. Central policy section `funding_sources`: id, provider, billing model, kind (`api-credits`, `promotional`,
   `prepaid`, `invoice`), declared amount (`Money`), `expires_at` (optional), `declared_at`, free-text note.
2. BARC tracks **consumption attributed** to a source = sum of reported costs for matching provider+billing
   since `declared_at`, ordered by earliest expiry. This is an estimate and labelled as such everywhere.
3. A funding source never increases any budget limit. Limits stay authoritative; funding only informs
   reporting and the optional strategy in [BARC-094](BARC-094.md).
4. Usage under one billing model is never attributed to a source of another billing model.
5. If a documented balance API exists for a provider in the future, it is a separate adapter capability
   (`SupportsBalanceQuery`) — not implemented here; reports must show "balance: not verifiable" otherwise.
6. Expired sources are reported with unconsumed declared amount as "expired (estimate)".

## Relevant components

- `src/Barc.Configuration/` — central policy section (extends [BARC-013](BARC-013.md)).
- `src/Barc.Core/Budget/FundingSource.cs`, `FundingAttribution.cs`.

## Proposed approach

Pure attribution function over ledger committed entries; no new ledger semantics. Wording in all outputs uses
"declared" and "attributed (estimated)".

## Expected artifacts

- Funding source model, validation rules, attribution function, report fragment model.

## Acceptance criteria

- [ ] Adding a funding source never changes the result of any reservation decision (property test).
- [ ] Attribution respects billing model separation and earliest-expiry-first ordering.
- [ ] Every rendered figure about a source is labelled as declared or estimated; no output says "balance" without
      "not verifiable".
- [ ] Validation rejects sources with unknown provider ids, negative amounts or `expires_at <= declared_at`.

## Required tests

- Two sources with different expiry → earliest consumed first.
- Subscription usage not attributed to API credits.
- Reservation outcomes identical with and without funding sources.

## Security considerations

The main risk is behavioral: credits could be used to justify unnecessary work. This task deliberately keeps
funding out of limit evaluation; [BARC-094](BARC-094.md) adds strictly bounded scheduling influence.

## Documentation updates

- `docs/architecture/budget.md` — funding sources and the "never claim balances" rule.
- `docs/operations/configuration-reference.md` — `funding_sources` in central policy.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-044](BARC-044.md) — Hierarchical budget scopes and period accounting
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.

