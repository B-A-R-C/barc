---
id: BARC-077
title: "Baseline comparison: no regressions in tests and coverage signals"
milestone: M7
priority: high
status: planned
dependencies: [BARC-076]
optional_dependencies: []
complexity: medium
risk: medium
---

# BARC-077: Baseline comparison: no regressions in tests and coverage signals

Milestone: [M7 — Secure Execution and Validation](../roadmap.md#m7)

## Problem statement

Passing tests after a change does not prove the change did not remove or disable tests. "Test simplification
must not silently remove important coverage." BARC needs to compare validation signals before and after a change.

## Objective

Run the validation pipeline on the baseline commit and on the change set, and fail validation when the change
introduces regressions in test outcomes, test counts or (where available) coverage signals.

## Detailed implementation requirements

1. `BaselineComparison` runs [BARC-076](BARC-076.md)'s pipeline on the unmodified baseline workspace (cached per
   commit + policy hash within a run) and on the changed workspace.
2. Rules (each configurable only towards stricter by central policy):
   - a required step that passed on baseline must pass after the change;
   - total executed test count must not decrease unless the plan explicitly declares test removal and the risk is
     at least `medium` (forces human authorization);
   - no individual test that passed on baseline may fail or disappear (identity from TRX/JUnit test names);
   - newly skipped tests count as disappeared;
   - coverage (optional; Cobertura/LCOV summary) must not drop by more than the policy threshold (default 0.0 pp).
3. If the baseline itself fails a required step, the comparison records `baseline_failed`; tasks other than
   reactive CI-failure fixes ([BARC-095](BARC-095.md)) are blocked.
4. Output: `ComparisonResult` embedded in the validation result with per-rule outcome and evidence (lists of
   removed/failed test names, counts, coverage delta).

## Relevant components

- `Barc.Core.Validation` (comparison rules, result model); test report parsers from BARC-076.

## Proposed approach

Normalize test identities (`assembly/class/method[params]`) and compare as sets; keep rules pure and unit-tested.
Cache baseline results in the state store keyed by commit SHA + validation plan hash to save cost.

## Expected artifacts

- `BaselineComparison`, rule implementations, coverage summary parsers, schema extension.

## Acceptance criteria

- [ ] A change that deletes a passing test fails comparison with the test name in evidence.
- [ ] A change that marks a test skipped fails comparison.
- [ ] Declared test removal escalates risk to at least `medium` and requires human authorization.
- [ ] Coverage drop above threshold fails; absent coverage data is reported as `not_available`, not `passed`.
- [ ] Baseline results are reused within a run for the same commit and validation plan.

## Required tests

- Set-comparison unit tests (added, removed, renamed, parameterized tests).
- Fixture repository end-to-end: delete test, skip test, weaken assertion (documented as *not* detectable).

## Security considerations

A malicious or careless agent may "fix" failures by deleting tests; this task makes that visible and blocking.
Weakened assertions are not detectable by counts — document this limitation and rely on human review and
advisory AI review ([BARC-102](BARC-102.md)).

## Documentation updates

- `docs/architecture/validation.md` — baseline comparison rules and limitations.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-076](BARC-076.md) — Validation pipeline with machine-readable results
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
