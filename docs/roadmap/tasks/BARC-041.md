---
id: BARC-041
title: "Usage and cost model: token usage and cost records by kind"
milestone: M4
priority: critical
status: done
dependencies: [BARC-003]
optional_dependencies: []
complexity: small
risk: medium
---

# BARC-041: Usage and cost model: token usage and cost records by kind

Milestone: [M4 — Budget and Cost Accounting](../roadmap.md#m4)

## Problem statement

BARC must account for AI usage before it may call any provider (ADR-0011). Today `Barc.Core.Budget` only has
`Money` and `CostKind`. There is no representation of token usage, of a single cost observation, or of the
difference between an estimate made before a call and the usage a provider reports afterwards. Without a precise
model, later components (ledger, gateway, reports) would each invent their own and blur estimated, reported and
billed figures.

## Objective

Define the immutable usage and cost value types that every budget-related component shares, with the
estimated/reported/billed distinction enforced by the type system rather than by convention.

## Detailed implementation requirements

1. Add `TokenUsage` (record struct): `InputTokens`, `OutputTokens`, `CachedInputTokens`, `CacheWriteTokens`,
   `ReasoningTokens` — all non-negative `long`; unknown components are `null`, never `0`. Provide `Total` that
   returns `null` if any component required for the total is unknown.
2. Add `UsageDimension` enum covering the dimensions a price table can price (input, output, cached input,
   cache write, reasoning, request) so prices are not tied to a fixed set of properties.
3. Add `CostRecord` (record): `Kind` (`CostKind`), `Amount` (`Money`), `Usage` (`TokenUsage?`), `ProviderId`,
   `ModelId`, `PriceTableVersion` (`string?`), `ObservedAt` (`DateTimeOffset`), `Source` (free text, e.g.
   `"price-table:2026-12-01"` or `"provider-response"`).
4. Invariants: `Estimated` records must carry `PriceTableVersion`; `Billed` records must carry a `Source`
   identifying the billing integration; amounts are never negative.
5. Add `CostSummary` that aggregates records per `CostKind` and currency and **never** sums across kinds or
   currencies (mixed sums throw `InvalidOperationException`).
6. All types live in `Barc.Core.Budget` with no package dependencies; formatting is culture-invariant.
7. Document the kinds in XML docs and in `docs/architecture/budget.md`.

## Relevant components

- `src/Barc.Core/Budget/` (existing `Money.cs`, `CostKind`).
- Consumers (planned): ledger [BARC-043](BARC-043.md), gateway [BARC-056](BARC-056.md), reports [BARC-047](BARC-047.md).

## Proposed approach

Keep the model small and data-only. Nullable token components express "the provider did not report this",
which is essential for fail-closed decisions downstream (an unknown output count cannot be assumed zero).
`CostSummary` is a read model built from records, not a mutable accumulator shared across threads.

## Expected artifacts

- `src/Barc.Core/Budget/TokenUsage.cs`, `UsageDimension.cs`, `CostRecord.cs`, `CostSummary.cs`.
- `tests/Barc.Core.Tests/Budget/TokenUsageTests.cs`, `CostRecordTests.cs`, `CostSummaryTests.cs`.

## Acceptance criteria

- [x] `TokenUsage.Total` is `null` when input or output tokens are unknown.
- [x] Constructing a `CostRecord` with negative amount, an `Estimated` kind without price table version, or a
      `Billed` kind without source throws `ArgumentException`.
- [x] `CostSummary` reports totals per (kind, currency); requesting a cross-kind total is impossible by API.
- [x] `Barc.Core` still has no package references.
- [x] XML documentation exists for all public members (build enforces).

## Required tests

- Usage with all components known / with output unknown → `Total` value / `null`.
- Negative token counts rejected.
- Estimated record without price table version rejected; reported record accepted without it.
- Summary of USD estimated + USD reported + EUR reported yields three separate buckets.
- `ToString()` output identical under `de-DE` and `en-US` cultures.

## Implementation notes

- **Non-overlapping components.** The task left the meaning of `Total` open, and providers count cached and
  reasoning tokens differently. The type therefore defines a contract: input, cached input, cache write and output
  do not overlap, and reasoning is an informational subset of output. `Total` is the sum of the four and is `null`
  if **any** of them is unknown. That is stricter than "input or output unknown" and fails closed. Adapters report
  `0`, not unknown, for caches they do not use.
- **Culture test.** Invariant globalization (BARC-002) makes `de-DE` impossible to select. The test asserts that
  mode, which is what guarantees identical output, and pins the exact invariant format.
- **Additions:** `TokenUsage +` (unknown stays unknown); the rule that reasoning tokens cannot exceed output;
  `CostRecord` rejects a default `Money`.

## Security considerations

Mislabeling an estimate as an actual charge would let a report understate spend. Making `Kind` mandatory and
preventing cross-kind sums removes that class of error. No secrets or provider payloads are stored in these types.

## Documentation updates

- `docs/architecture/budget.md` — cost kinds and usage model section.
- `docs/product/glossary.md` — "estimated cost", "reported usage", "billed cost".

## Dependencies

- **Blocking** (must be done first):
  - [BARC-003](BARC-003.md) — Core domain skeleton: task lifecycle state machine and finding model
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
- `CostKind` semantics in code and `docs/architecture/budget.md` are identical (reviewed side by side).
