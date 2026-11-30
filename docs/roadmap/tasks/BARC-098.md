---
id: BARC-098
title: "Review gateway port, decision model and independence rules"
milestone: M10
priority: critical
status: planned
dependencies: [BARC-021]
optional_dependencies: []
complexity: medium
risk: high
---

# BARC-098: Review gateway port, decision model and independence rules

Milestone: [M10 — Review Integrations](../roadmap.md#m10)

## Problem statement

ADR-0015 requires review to be an independent port, and the lifecycle (ADR-0010) forbids agents from accepting their
own work. There is no review abstraction yet, so "approved" has no defined meaning, and nothing prevents an
AI review produced by the same session or model configuration from counting as approval.

## Objective

Define the review gateway port, the review request and decision model, and an `IndependencePolicy` that decides
whether a set of decisions satisfies the effective review requirements for a task.

## Detailed implementation requirements

1. `ReviewRequest`: task id, plan hash, change-set reference and content hash, risk level, validation results,
   evidence summary, reported cost, producing identity (agent session id, provider id, model id, provider account
   reference, BARC installation identity).
2. `ReviewDecision`: outcome (`approved`, `changes-requested`, `rejected`, `pending`), reviewer identity, reviewer
   kind (`human`, `ai`, `system`), integration id, timestamp, the change-set hash the decision applies to, optional
   comments (untrusted text).
3. `IReviewGateway` port: `SubmitAsync(ReviewRequest)`, `GetDecisionsAsync(task id)`; adapters in later tasks.
4. Independence rules (`IndependencePolicy`, pure function):
   - A decision counts only if it applies to the current change-set hash (stale approvals are ignored).
   - A decision never counts if the reviewer identity equals the producer identity, or if reviewer kind is `ai` and
     it shares agent session, or provider account *and* model id with the producer.
   - AI decisions are advisory unless central policy explicitly allows them to satisfy requirements, and only for
     `low` risk.
   - `high` and `critical` risk require at least one `human` approval regardless of configuration.
   - `required_approvals` (effective policy, min of central and repository) counts distinct qualifying reviewers.
   - Any `rejected` from a qualifying reviewer rejects; any `changes-requested` returns the task to `Planned`.
5. Result type: `ReviewEvaluation` (satisfied / not satisfied / rejected / changes requested) with per-decision reasons.
6. The orchestrator moves tasks to `Completed` only via platform reconciliation of a human merge; review evaluation
   gates whether BARC marks a proposal ready-for-review and is reported, but BARC still never merges (ADR-0012).

## Relevant components

- `Barc.Core.Review` (new namespace): `IReviewGateway`, `ReviewRequest`, `ReviewDecision`, `IndependencePolicy`.
- Effective policy (BARC-014) for `required_approvals` and AI-review allowance.

## Proposed approach

Keep the model platform-neutral and the independence decision a pure function with an exhaustive rule table so it
can be audited and property-tested. Identity comparison uses normalized, typed identities, not display names.

## Expected artifacts

- `src/Barc.Core/Review/*.cs`; `docs/integrations/review-systems.md` contract section; tests.

## Acceptance criteria

- [ ] Self-review (same identity) never satisfies any requirement (property test over random decision sets).
- [ ] An AI approval never satisfies requirements for `medium`, `high` or `critical` risk.
- [ ] `high`/`critical` without a human approval is never satisfied, even with `required_approvals: 1` and AI approval allowed.
- [ ] Approvals for an older change-set hash are ignored.
- [ ] Each decision in an evaluation carries a reason code explaining whether it counted.

## Required tests

- Rule table test covering every reviewer kind × risk level × identity relation.
- Distinct-reviewer counting (same human approving twice counts once).
- `changes-requested` maps to lifecycle transition `Review → Planned`.

## Security considerations

- Reviewer comments are untrusted and never parsed as commands.
- Identity spoofing: adapters must supply authenticated identities; the port documents this as an adapter obligation.

## Documentation updates

- `docs/integrations/review-systems.md` (port, decision model, independence rules).
- `docs/architecture/task-lifecycle.md` (review state semantics).

## Dependencies

- **Blocking** (must be done first):
  - [BARC-021](BARC-021.md) — Task aggregate completion: plans, attempts, authorization records and risk changes
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
- Independence rules in documentation are a verbatim match of the implemented rule table.
