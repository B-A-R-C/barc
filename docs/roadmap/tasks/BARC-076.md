---
id: BARC-076
title: "Validation pipeline with machine-readable results"
milestone: M7
priority: critical
status: planned
dependencies: [BARC-073, BARC-075]
optional_dependencies: []
complexity: medium
risk: medium
---

# BARC-076: Validation pipeline with machine-readable results

Milestone: [M7 — Secure Execution and Validation](../roadmap.md#m7)

## Problem statement

"An agent's statement that a change is correct is not sufficient evidence." BARC needs an independent,
deterministic validation stage that runs the repository's required commands on the final change set and
produces machine-readable results that decide whether a task may proceed to review.

## Objective

Implement the validation pipeline: run required and optional validation commands from effective policy inside the
sandbox against the change set, record structured results, and map them to task transitions
(`Validating → Review` only if every required step passes).

## Detailed implementation requirements

1. `ValidationPipeline.RunAsync(ValidationPlan, EphemeralWorkspace)` where `ValidationPlan` is derived from
   `validation.required` / `validation.optional` and the task's plan (which may add, never remove, steps).
2. Steps run sequentially in declared order in a *fresh* sandbox session (not the agent's session) via
   [BARC-073](BARC-073.md); a failed required step stops remaining required steps unless policy sets `continue_on_failure`
   for reporting.
3. `ValidationResult` (versioned JSON, `schema_version: 1`): per step `{name, argv, required, status:
   passed|failed|timed_out|error|skipped, exit_code, duration_ms, output_excerpt, output_truncated,
   artifacts[]}`, overall `verdict: passed|failed|incomplete`, environment summary (isolation level, image
   digest), change-set hash.
4. Verdict rules: `passed` only if every required step `passed`; `incomplete` if any required step `error` or
   `timed_out`; optional step failures are reported but do not change the verdict.
5. Optional parsers for common test reports (TRX, JUnit XML) extract counts (passed/failed/skipped) when the
   command produces them at a policy-declared path; parsing failures are reported, never treated as success.
6. A task with verdict other than `passed` transitions to `Failed` with the validation result attached; the
   result is part of the run report ([BARC-027](BARC-027.md)).
7. Validation must re-run even if the agent already ran `run_validation` during the loop.

## Relevant components

- `Barc.Core.Validation` namespace: pipeline, result model, report parsers.
- Command execution (BARC-073), change set (BARC-075), task aggregate.

## Proposed approach

Treat validation as a pure orchestration over the runner protocol; parsers are isolated, size-limited and fuzzable
([BARC-104](BARC-104.md)). Record the exact argv and image digest so maintainers can reproduce results.

## Expected artifacts

- `ValidationPipeline`, `ValidationResult` + schema `schemas/barc-validation-result.v1.schema.json`,
  TRX/JUnit parsers, Markdown rendering for PR bodies.

## Acceptance criteria

- [ ] A required step returning non-zero yields verdict `failed` and the task cannot reach `Review`.
- [ ] A timed-out required step yields `incomplete`, never `passed`.
- [ ] Optional step failure is visible in the result but verdict stays `passed`.
- [ ] Results validate against the published JSON Schema.
- [ ] Validation runs in a sandbox session distinct from the agent session (asserted via session ids).
- [ ] A validation step that modifies tracked files in the workspace fails the step (validation must observe, not change, the change set); results are bound to `change_set_sha256` as described in `docs/architecture/validation.md`.

## Required tests

- Verdict matrix tests (all status combinations).
- Fixture repositories with passing/failing/hanging commands.
- TRX and JUnit parsing tests including malformed and oversized reports.

## Security considerations

Test output is untrusted and may contain injection payloads aimed at later AI review; excerpts are bounded and
marked untrusted. A malicious repository can make its tests always pass; validation proves "the repository's own
checks pass", not correctness — reports must say so. Baseline comparison ([BARC-077](BARC-077.md)) adds regression
protection.

## Documentation updates

- `docs/architecture/validation.md` — pipeline, verdict rules, result schema.
- `docs/operations/configuration-reference.md` — `validation.*` runtime semantics.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-073](BARC-073.md) — Command execution: argv only, allowlist, timeouts, process-tree termination, output limits
  - [BARC-075](BARC-075.md) — Change-set extraction and policy enforcement on the actual diff
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
- The verdict rules in `docs/architecture/validation.md` match the implemented verdict matrix tests.
