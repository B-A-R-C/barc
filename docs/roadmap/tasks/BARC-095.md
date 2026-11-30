---
id: BARC-095
title: "Reactive workflow: CI failure investigation"
milestone: M9
priority: high
status: planned
dependencies: [BARC-091]
optional_dependencies: []
complexity: medium
risk: medium
---

# BARC-095: Reactive workflow: CI failure investigation

Milestone: [M9 — Autonomous Operation and Budget-Aware Scheduling](../roadmap.md#m9)

## Problem statement

A failing build or test on the default branch is the most common reactive trigger. Maintainers want a fast,
evidence-backed diagnosis and, where policy allows, a proposed fix — not a speculative rewrite.

## Objective

Implement the `reactive-investigation` and `reactive-fix` run types for CI failures: collect evidence, reproduce
the failure in the sandbox, record a diagnosis finding, and optionally plan a minimal fix through the normal pipeline.

## Detailed implementation requirements

1. Input: normalized `ci-failure` trigger (commit SHA, job/check identifiers, log artifact references).
2. Fetch logs through the platform port with size limits (e.g. last 2 MiB per job); treat them as untrusted data.
3. Reproduce: run the configured required validation commands at the failing commit in the sandbox. Record whether
   the failure reproduces (`reproduced`, `not-reproduced`, `environment-dependent`).
4. Produce a finding (category `correctness` or `testing`) with evidence: failing command, exit code, extracted
   error excerpt (bounded), suspected files; fingerprint keyed on failing test/step identity, not on log text.
5. Flaky detection: if not reproduced after N=2 attempts, record `suspected-flaky` and do not propose a code fix.
6. For `propose-fix`: planner receives the diagnosis; the plan must include the reproducing command as a required
   validation that must fail before and pass after the change.
7. If the failing commit is itself a BARC proposal merge, link to the original task for outcome measurement
   ([BARC-097](BARC-097.md)) as a potential regression.
8. Deduplicate repeated failures of the same step across commits into one finding with updated evidence.

## Relevant components

- `Barc.Core.Reactive.CiFailure` (new); sandbox runner (BARC-070); validation pipeline (BARC-076);
  GitHub check/log access (BARC-081/082).

## Proposed approach

Compose existing stages: the reactive workflow is a run plan variant with a scoped analysis step. Reuse baseline
comparison ([BARC-077](BARC-077.md)) to demonstrate fail-before/pass-after.

## Expected artifacts

- `src/Barc.Core/Reactive/CiFailure/*.cs`, run plan variant, tests with recorded fixture logs.

## Acceptance criteria

- [ ] A fixture repository with a deterministic failing test yields a `reproduced` diagnosis finding with evidence.
- [ ] A non-reproducible failure yields `suspected-flaky` and no plan.
- [ ] A fix proposal is only published if the reproducing command failed before and passes after.
- [ ] Ten repeated failures of the same test produce one finding.
- [ ] Log excerpts in findings are bounded and passed through secret scanning ([BARC-079](BARC-079.md)).

## Required tests

- Fixture: failing unit test; fixture: flaky test (fails 1/3); fixture: environment-only failure.
- Fingerprint stability across commits for the same failing test.

## Security considerations

- CI logs may contain secrets or injected instructions; they are redacted, truncated and wrapped as untrusted
  content in prompts ([BARC-057](BARC-057.md)).
- Reproduction runs in the sandbox without network unless the command is explicitly allowed.

## Documentation updates

- `docs/architecture/discovery-and-planning.md` (reactive workflows).
- `docs/operations/github-actions.md` (wiring `workflow_run` failures to BARC safely).

## Dependencies

- **Blocking** (must be done first):
  - [BARC-091](BARC-091.md) — Trigger model: schedule, manual and event triggers mapped to run types
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
- End-to-end test with the fake provider demonstrates investigation and fix proposal flows.
