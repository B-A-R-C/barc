---
id: BARC-114
title: "1.0 release readiness review"
milestone: M12
priority: critical
status: planned
dependencies: [BARC-110, BARC-111, BARC-112, BARC-113]
optional_dependencies: []
complexity: small
risk: low
---

# BARC-114: 1.0 release readiness review

Milestone: [M12 — First Stable Release](../roadmap.md#m12)

## Problem statement

A 1.0 release signals production readiness and stability guarantees. The decision must be based on verifiable
criteria, not on the calendar.

## Objective

Perform a structured release readiness review against measurable criteria and record the go/no-go decision.

## Detailed implementation requirements

1. Readiness checklist, each item with evidence links:
   - all `critical` and `high` priority tasks in M0–M11 are `done` or explicitly deferred by maintainer decision
     recorded in the roadmap;
   - security review ([BARC-109](BARC-109.md)) has zero open critical/high findings;
   - public surface frozen with CI compatibility checks ([BARC-111](BARC-111.md));
   - distribution channels verified ([BARC-112](BARC-112.md));
   - dogfooding exit criteria met ([BARC-113](BARC-113.md)) or misses accepted with rationale;
   - runbooks complete ([BARC-110](BARC-110.md));
   - CI green on all supported platforms for the release commit; test suite includes the adversarial corpus;
   - platform: release targets a supported .NET LTS release per ADR-0003 (or a superseding ADR explains otherwise);
   - documentation: no page describes planned features as implemented (review of every status line);
   - `IMPLEMENTATION_STATUS.md` and `CHANGELOG.md` updated; all ADRs in `Proposed` state resolved or listed as
     known open decisions.
2. Review meeting/record with at least two maintainers; decision and dissent recorded in
   `docs/governance/release-and-versioning.md` release log.
3. On "no-go", create tasks for each failed item and schedule re-review.

## Relevant components

- Roadmap, governance docs, release workflow.

## Proposed approach

Automate what can be automated (task status from `tasks.json`, CI status, open security findings) into a readiness
report script; the remainder is a signed-off manual checklist.

## Expected artifacts

- Readiness report, decision record, tagged release on "go".

## Acceptance criteria

- [ ] Every checklist item has linked evidence.
- [ ] Automated readiness report shows zero open critical/high tasks (or recorded deferrals).
- [ ] Decision recorded with participating maintainers (roles, not personal data beyond what they choose to publish).

## Required tests

- Readiness report script tested against `tasks.json` fixtures.

## Security considerations

- Release tag created only through the protected release workflow.

## Documentation updates

- `docs/governance/release-and-versioning.md`, `docs/roadmap/roadmap.md`, `IMPLEMENTATION_STATUS.md`, `CHANGELOG.md`.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-110](BARC-110.md) — Operations runbooks and troubleshooting completion
  - [BARC-111](BARC-111.md) — Public surface freeze: configuration, CLI, report formats and extension contracts
  - [BARC-112](BARC-112.md) — Distribution: .NET tool, container image and GitHub Action release
  - [BARC-113](BARC-113.md) — Dogfooding period on BARC's own repository with measured outcomes
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
- The go/no-go decision is recorded regardless of outcome.
