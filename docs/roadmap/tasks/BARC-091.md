---
id: BARC-091
title: "Trigger model: schedule, manual and event triggers mapped to run types"
milestone: M9
priority: high
status: planned
dependencies: [BARC-088, BARC-090]
optional_dependencies: []
complexity: medium
risk: medium
---

# BARC-091: Trigger model: schedule, manual and event triggers mapped to run types

Milestone: [M9 — Autonomous Operation and Budget-Aware Scheduling](../roadmap.md#m9)

## Problem statement

Configuration already declares triggers (`triggers.manual`, `triggers.schedule`, `triggers.events`), but there is no
model that maps an incoming trigger to a run type with bounded scope. Without it, a noisy event source could start
arbitrary work, and the same trigger delivered twice could start two runs.

## Objective

Define a trigger model that turns manual requests, schedules and platform events into typed, deduplicated run
requests with an explicit run type and scope, honoring the effective policy.

## Detailed implementation requirements

1. Introduce `Trigger` (kind: `manual`, `schedule`, `event`; source id; occurred-at; idempotency key) and
   `RunRequest` (run type, scope, originating trigger, requested-by actor).
2. Mapping table (data, not code branches) from `TriggerEvent` + `TriggerAction` to run type:
   `ci-failure/investigate` → `reactive-investigation`; `*/propose-fix` → `reactive-fix`;
   `*/discover` → `discovery`; scheduled → `maintenance`; manual → as requested.
3. Reject triggers disabled by configuration or central policy with a recorded reason (no silent drop).
4. Scope reactive runs to the event's evidence: e.g. a CI failure scopes analysis to the failing job's logs and
   referenced files; it must not start a full discovery pass.
5. Deduplicate: identical idempotency keys (event delivery id, or schedule slot `schedule:<cron-slot-utc>`) map
   to the same run id ([BARC-024](BARC-024.md)).
6. Apply per-trigger quotas from [BARC-048](BARC-048.md) before creating a run request.
7. Manual triggers record the requesting human identity from the platform event (`workflow_dispatch` actor).
8. Schedules are owned by the hosting CI (cron in the workflow); BARC only validates that `triggers.schedule` is
   enabled and derives the slot key from the event timestamp.
9. CLI: `barc run --trigger-file <event.json>` accepts a normalized trigger document produced by the event intake
   ([BARC-088](BARC-088.md)).

## Relevant components

- `Barc.Core.Orchestration.Triggers` (new): `Trigger`, `RunRequest`, `TriggerMapper`.
- `Barc.Configuration.Model.TriggerSettings` (existing).
- `Barc.Integrations.GitHub` event intake (BARC-088) produces normalized triggers.

## Proposed approach

Keep platform specifics out of Core: the GitHub adapter normalizes webhook/Actions payloads into `Trigger`; the
mapper is a pure function `(Trigger, EffectivePolicy) → RunRequest | Rejection` that is trivially unit-testable.

## Expected artifacts

- `src/Barc.Core/Orchestration/Triggers/*.cs`
- `schemas/barc-trigger.v1.schema.json` for the normalized trigger document.
- Tests in `tests/Barc.Core.Tests/Orchestration/TriggerMapperTests.cs`.

## Acceptance criteria

- [ ] Every combination of `TriggerEvent` × `TriggerAction` maps to exactly one documented run type (table test).
- [ ] Disabled triggers produce a `Rejection` with a stable reason code and are reported in the run report.
- [ ] Two deliveries with the same idempotency key yield one run id.
- [ ] A CI-failure trigger produces a run whose scope contains only the referenced files/jobs.
- [ ] Quota exhaustion rejects the trigger with reason `quota-exceeded` without creating a run.

## Required tests

- Mapping table exhaustiveness test over enum values.
- Schedule slot key is stable across clock skew within the same slot.
- Manual trigger without an authenticated actor is rejected.
- Schema conformance test for normalized trigger documents.

## Security considerations

- Trigger payloads are untrusted; only fields in the normalized schema are read, with size limits.
- Event-supplied text (issue bodies, commit messages) never influences run type or scope beyond referenced paths,
  which are validated against path policy.

## Documentation updates

- `docs/architecture/overview.md` (triggers).
- `docs/operations/configuration-reference.md` (`triggers` semantics).
- `docs/operations/github-actions.md` (schedule and dispatch setup).

## Dependencies

- **Blocking** (must be done first):
  - [BARC-088](BARC-088.md) — Event intake: fork safety, recursion guards and delivery deduplication
  - [BARC-090](BARC-090.md) — Run orchestrator: end-to-end pipeline with checkpoints and resume
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
- The trigger-to-run-type table in documentation is generated from or tested against the code table.
