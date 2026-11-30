---
id: BARC-101
title: "HAIRS integration contract and adapter"
milestone: M10
priority: medium
status: planned
dependencies: [BARC-098]
optional_dependencies: [BARC-100]
complexity: medium
risk: medium
---

# BARC-101: HAIRS integration contract and adapter

Milestone: [M10 — Review Integrations](../roadmap.md#m10)

## Problem statement

HAIRS (Human <> AI Review System) is an independent project for rigorous review and approval. BARC must be able to
integrate with it without depending on HAIRS internals, and HAIRS must not depend on BARC. At the time of writing,
no HAIRS API is assumed to exist in a specific form.

## Objective

Produce a jointly reviewable integration contract (specification first) and, once HAIRS publishes a compatible API,
an adapter implementing the review gateway port against that contract.

## Detailed implementation requirements

1. **Phase 1 — specification (required for this task):** write `docs/integrations/review-systems.md#hairs` describing
   the minimum contract BARC needs: submit review request (same envelope as [BARC-100](BARC-100.md)), query decisions,
   decision fields required by the independence policy ([BARC-098](BARC-098.md)), identity semantics, versioning and
   error model. Mark every assumption as an assumption.
2. List what BARC provides to HAIRS (evidence bundle: plan, diff reference, validation results, risk assessment,
   cost) and what BARC requires back (decision, reviewer identity and kind, change-set hash binding).
3. Define capability negotiation: BARC sends `contract_version`; HAIRS replies with supported versions; mismatch is a
   configuration error, not a silent fallback.
4. **Phase 2 — adapter (conditional):** implement only against a published HAIRS API version. If none exists when
   this task is picked up, the task completes Phase 1, and Phase 2 is split into a follow-up task.
5. If HAIRS can speak the webhook envelope, configure the webhook adapter instead of writing new code.
6. Configuration: `review.integrations: [hairs]` in repository config only *requests* HAIRS; endpoint and credentials
   come from central policy.

## Relevant components

- `docs/integrations/review-systems.md`; `Barc.Core.Review` port; optional future `Barc.Integrations.Hairs`.

## Proposed approach

Contract-first with explicit non-assumptions: BARC does not assume HAIRS's internal review process, scoring or AI use.
The only semantic BARC relies on is the decision model and identity binding.

## Expected artifacts

- Contract specification section and JSON Schemas (reusing BARC-100 schemas where possible).
- Conformance test kit: a set of example request/decision documents HAIRS can test against.
- Adapter code only in Phase 2.

## Acceptance criteria

- [ ] The specification lists every field BARC reads, with type, required/optional and meaning.
- [ ] The specification contains no statements about HAIRS internals beyond the contract.
- [ ] Example documents validate against the published schemas (test).
- [ ] If Phase 2 is implemented: adapter passes the conformance kit against a HAIRS test endpoint or recorded fixtures.
- [ ] Without HAIRS configured, BARC behavior is unchanged (test).

## Required tests

- Schema validation of conformance examples.
- Version negotiation mismatch produces a clear configuration error.

## Security considerations

- Same transport and signature requirements as the webhook adapter; HAIRS decisions are subject to the same
  independence rules — HAIRS AI reviews are advisory unless policy allows otherwise.

## Documentation updates

- `docs/integrations/review-systems.md` (HAIRS contract).
- `docs/architecture/extensibility.md` (review integration extension point).

## Dependencies

- **Blocking** (must be done first):
  - [BARC-098](BARC-098.md) — Review gateway port, decision model and independence rules
- **Optional** (useful, not required):
  - [BARC-100](BARC-100.md) — Signed webhook review adapter

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
- The HAIRS contract is reviewed by HAIRS maintainers or explicitly marked "pending HAIRS review" in the document.
