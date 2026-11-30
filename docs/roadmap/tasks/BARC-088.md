---
id: BARC-088
title: "Event intake: fork safety, recursion guards and delivery deduplication"
milestone: M8
priority: critical
status: planned
dependencies: [BARC-024, BARC-048, BARC-087]
optional_dependencies: []
complexity: medium
risk: high
---

# BARC-088: Event intake: fork safety, recursion guards and delivery deduplication

Milestone: [M8 — GitHub Integration](../roadmap.md#m8)

## Problem statement

Event-triggered runs (CI failures, labels, advisories) are where privileged automation is most often abused:
fork pull requests, `pull_request_target`, bot loops (BARC reacting to its own PRs) and duplicate deliveries can
cause credential exposure, runaway spending or duplicate proposals.

## Objective

Implement event intake that classifies incoming platform events, rejects unsafe or self-triggered ones,
deduplicates deliveries, and converts permitted events into run requests subject to budget quotas.

## Detailed implementation requirements

1. `EventIntake.Accept(PlatformEvent) -> IntakeDecision` (`accepted(run request)`, `ignored(reason)`,
   `rejected(reason)`), pure and fully unit-tested; GitHub adapter maps the Actions event payload
   (`GITHUB_EVENT_NAME`, `GITHUB_EVENT_PATH`) to `PlatformEvent`.
2. Fork safety: events whose head repository differs from the base repository never produce runs with
   credentials; they may at most produce an unprivileged "investigate" run if central policy allows, with no
   provider calls unless explicitly permitted.
3. Never act on `pull_request_target` events by executing PR head code; reject them unless the run type is a
   no-execution report.
4. Recursion guard: ignore events whose actor or sender is the BARC App identity or whose head branch has the BARC
   branch prefix, except reconciliation events ([BARC-086](BARC-086.md)).
5. Delivery dedup: compute an idempotency key from (event type, delivery/run id, head SHA) via
   [BARC-024](BARC-024.md); duplicate keys are ignored.
6. Authorization of requesters: label- or comment-triggered requests count only from users with write
   permission (checked via API); others are ignored with a logged reason.
7. Map accepted events to run types per `triggers.events` in configuration; unknown events are ignored.
8. Quotas: each accepted event reserves against per-trigger quotas from [BARC-048](BARC-048.md); exceeding
   quotas yields `rejected(quota_exceeded)`.
9. Every decision is logged and audited with the reason code.

## Relevant components

- `Barc.Core.Platforms.EventIntake`; GitHub event mapper; idempotency store; budget quotas.

## Proposed approach

Keep the decision logic platform-neutral; the GitHub mapper is a thin parser of the event JSON with a fixture
corpus of real-shaped payloads (sanitized). Use the workflow-level `concurrency` group as a second layer.

## Expected artifacts

- `EventIntake`, decision reason codes, GitHub event mapper, fixture payloads, documentation table of event handling.

## Acceptance criteria

- [ ] Fork PR events never produce a credentialed run (fixture test).
- [ ] Events triggered by the BARC identity or BARC branches are ignored (except reconciliation).
- [ ] The same delivery processed twice produces one run request.
- [ ] Label/comment requests from users without write permission are ignored.
- [ ] Exceeding per-trigger quotas rejects further events within the period.

## Required tests

- Decision table tests for every rule; mapper tests with fixture payloads; dedup across process restarts using the state store.

## Security considerations

Event payload fields (titles, branch names, comment bodies) are attacker-controlled; never interpolate them into
shell commands or workflow expressions (`${{ }}` injection) — the workflow passes the event file path only and the
CLI parses it. Default-deny for unknown events.

## Documentation updates

- `docs/integrations/github.md` — event handling, fork safety, recursion guard.
- `docs/operations/github-actions.md` — supported triggers.
- `docs/security/threat-model.md` — workflow manipulation and budget-exhaustion via events.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-024](BARC-024.md) — Run identity, idempotency keys and duplicate-run detection
  - [BARC-048](BARC-048.md) — Budget-exhaustion defenses: per-trigger quotas and event rate limiting
  - [BARC-087](BARC-087.md) — GitHub Actions packaging with a two-job privilege split
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
- The event handling table in `docs/integrations/github.md` is generated from or verified against the decision reason codes.
