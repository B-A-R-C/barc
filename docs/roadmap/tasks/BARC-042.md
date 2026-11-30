---
id: BARC-042
title: "Operator price table: versioned, effective-dated, never hardcoded"
milestone: M4
priority: critical
status: planned
dependencies: [BARC-041, BARC-013]
optional_dependencies: []
complexity: medium
risk: medium
---

# BARC-042: Operator price table: versioned, effective-dated, never hardcoded

Milestone: [M4 — Budget and Cost Accounting](../roadmap.md#m4)

## Problem statement

Budget enforcement needs prices, but prices change, differ per model, dimension and contract, and must never be
hardcoded (ADR-0007, ADR-0011). Operators need to supply prices they have verified for their own accounts, with
effective dates so historic estimates remain explainable.

## Objective

Define, load and validate an operator-supplied, versioned price table and a lookup that returns the price in
effect at a given instant — or a definite "unknown", which callers must treat as "no spend permitted".

## Detailed implementation requirements

1. File format (YAML, same safe subset and scanner as repository configuration — reuse `YamlSecurityScanner`):
   ```yaml
   schema_version: 1
   version: "2026-12-01"            # operator-chosen identifier, recorded on every estimate
   currency: USD
   prices:
     - provider: anthropic
       model: example-model-id       # opaque string, compared ordinally
       billing: api-usage            # BillingModel; prices are per billing model
       effective_from: 2026-12-01T00:00:00Z
       effective_until: null         # exclusive; null = open-ended
       per_million_tokens:
         input: 3.00
         output: 15.00
         cached_input: 0.30
       per_request: 0.0
   ```
2. Loaded from the central policy location ([BARC-013](BARC-013.md)), never from the repository. Repository
   content cannot supply or override prices.
3. Validation (diagnostic codes in a new `PRC0xxx` range): non-negative decimals; `effective_from <
   effective_until`; no overlapping effective intervals for the same (provider, model, billing); ISO currency;
   single currency per table; unknown keys are errors; size limit 1 MiB.
4. `IPriceTable.TryGetPrice(provider, model, billing, at)` returns a `ModelPrice` or `PriceLookup.Unknown` with
   a reason (`no-entry`, `not-yet-effective`, `expired`, `dimension-unpriced`).
5. `CostEstimator.Estimate(price, TokenUsage)` produces an `Estimated` `CostRecord` (from [BARC-041](BARC-041.md))
   with the table `version`; if usage contains a dimension the price does not cover, the result is unknown,
   not zero.
6. Rounding: compute in `decimal`, round **up** to 6 decimal places (never under-estimate).
7. No price data ships in the repository other than clearly fictitious test fixtures.

## Relevant components

- `src/Barc.Configuration/Pricing/` (loader, validator, raw DTOs).
- `src/Barc.Core/Budget/` (`IPriceTable`, `ModelPrice`, `CostEstimator`).

## Proposed approach

Reuse the configuration pipeline (scanner → strict binding → semantic validation) so hostile-input defenses are
shared. Represent effective intervals as half-open `[from, until)` in UTC. Make "unknown" a first-class result
type to force callers to handle it.

## Expected artifacts

- `schemas/barc-prices.v1.schema.json`.
- `src/Barc.Configuration/Pricing/PriceTableLoader.cs`, `PriceTableValidator.cs`.
- `src/Barc.Core/Budget/IPriceTable.cs`, `ModelPrice.cs`, `PriceLookup.cs`, `CostEstimator.cs`.
- `examples/central-policy/prices.example.yaml` (fictitious values, labelled as such).

## Acceptance criteria

- [ ] Overlapping intervals for the same key are rejected with a located diagnostic.
- [ ] Lookup at an instant before `effective_from` or at/after `effective_until` returns `Unknown` with reason.
- [ ] Estimating usage with an unpriced dimension (e.g. reasoning tokens reported but not priced) returns unknown.
- [ ] Estimates round up and carry the table `version`.
- [ ] `grep` of `src/` finds no numeric price literals outside tests.

## Required tests

- Valid table round-trips; boundary instants at `effective_from`/`effective_until`.
- Overlap, negative price, mixed currency, unknown key, anchors/aliases → errors.
- Estimation arithmetic with 1 token, 1M tokens and very large counts (no overflow; decimal).
- Rounding up of sub-micro amounts.

## Security considerations

A manipulated price table could make expensive calls look free; it is therefore operator-only input and its
`version` and file hash are recorded in the audit log. Underestimation is the dangerous direction, so rounding
and unknown handling are biased toward overestimation.

## Documentation updates

- `docs/architecture/budget.md` — price table and estimation.
- `docs/operations/configuration-reference.md` — central policy price table section.
- `docs/operations/deployment.md` — where operators place the price table.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-041](BARC-041.md) — Usage and cost model: token usage and cost records by kind
  - [BARC-013](BARC-013.md) — Central operator policy file: model, loading and validation
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
- The example price table is clearly marked as fictitious and is validated by a test.
