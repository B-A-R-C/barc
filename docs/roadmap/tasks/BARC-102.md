---
id: BARC-102
title: "Independent advisory AI review"
milestone: M10
priority: medium
status: planned
dependencies: [BARC-056, BARC-098]
optional_dependencies: []
complexity: medium
risk: medium
---

# BARC-102: Independent advisory AI review

Milestone: [M10 — Review Integrations](../roadmap.md#m10)

## Problem statement

An independent AI review (different model, provider or session) can catch defects before humans spend time on a
proposal. It must never be mistaken for independent approval or be allowed to lower risk.

## Objective

Add an optional advisory review step that asks a differently configured model to review the change set and plan,
records the result as an `ai` decision with findings, and feeds concerns back into the run report and PR body.

## Detailed implementation requirements

1. Model selection for activity `review` must differ from the producer's configuration: different provider, or
   different model id, and always a fresh session with no shared conversation state. If no distinct configuration
   is allowed by policy, the step is skipped and reported.
2. Input: plan, diff (bounded), validation results; untrusted-content isolation per [BARC-057](BARC-057.md).
3. Output: structured review (schema-validated, [BARC-058](BARC-058.md)) with `concerns[]` (severity, file, evidence)
   and an overall recommendation.
4. Map to a `ReviewDecision` of kind `ai` via the gateway; counts toward requirements only under BARC-098 rules.
5. High-severity concerns can raise task risk or block publication (`changes-requested` → re-plan); they can never
   lower risk or waive validation.
6. Cost is reserved through the metered gateway ([BARC-056](BARC-056.md)) and attributed to the task.
7. Configurable: off by default; enabled per central policy and repository `models.activities.review`.

## Relevant components

- `Barc.Core.Review.AdvisoryReview` (new); provider gateway; model selection resolver (BARC-052).

## Proposed approach

Treat the AI reviewer as another provider call with a strict output schema; the deterministic independence policy
decides its weight. Test with the scripted fake provider.

## Expected artifacts

- `src/Barc.Core/Review/AdvisoryReview*.cs`, output schema, tests.

## Acceptance criteria

- [ ] When producer and reviewer configurations are identical, the step is skipped with reason `not-independent`.
- [ ] A high-severity concern returns the task to `Planned` and never publishes.
- [ ] AI review output never lowers risk (property test).
- [ ] Malformed review output is rejected and recorded as a failed advisory step without affecting the task outcome
      beyond "review unavailable".
- [ ] Review cost appears in the task's cost record.

## Required tests

- Independence configuration matrix test.
- Fake-provider scripted reviews: approve, concerns-low, concerns-high, malformed.

## Security considerations

- A diff containing prompt-injection text must not cause the reviewer to approve; regardless, AI approval carries no
  authority for medium+ risk.

## Documentation updates

- `docs/integrations/review-systems.md` (advisory AI review).
- `docs/architecture/ai-providers.md` (`review` activity).

## Dependencies

- **Blocking** (must be done first):
  - [BARC-056](BARC-056.md) — Metered provider gateway: budget reservation around every provider call
  - [BARC-098](BARC-098.md) — Review gateway port, decision model and independence rules
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
