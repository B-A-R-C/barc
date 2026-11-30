---
id: BARC-078
title: "Performance claim verification with repeated measurements"
milestone: M7
priority: medium
status: planned
dependencies: [BARC-076]
optional_dependencies: []
complexity: medium
risk: low
---

# BARC-078: Performance claim verification with repeated measurements

Milestone: [M7 — Secure Execution and Validation](../roadmap.md#m7)

## Problem statement

Performance findings and changes are easy to justify with plausible-sounding reasoning and hard to verify.
"Performance improvements must be supported by meaningful measurements." Single benchmark runs are noisy,
especially on shared CI runners.

## Objective

Provide a validation step type that runs a policy-defined benchmark command on baseline and change, repeats
measurements, and accepts a performance claim only when the improvement is statistically and practically
significant.

## Detailed implementation requirements

1. Benchmark steps are ordinary commands (e.g. `commands.benchmarks`) marked in the plan as
   `kind: benchmark` with a result file path and format (BenchmarkDotNet JSON export, or a generic
   `{name, unit, samples[]}` JSON format defined by BARC).
2. Run baseline and change alternately (A/B/A/B…) for `n` rounds (default 5, policy-capped) in the same sandbox
   image and resource limits to reduce drift.
3. Decision: for each claimed metric compute median and a bootstrap 95% confidence interval of the relative
   difference; accept only if the interval excludes zero *and* the median improvement exceeds the plan's minimum
   effect size (default 5%). Otherwise verdict `not_demonstrated`.
4. Regressions in non-claimed metrics beyond the effect size are reported as warnings.
5. Results include raw samples, environment (isolation level, CPU limit, image digest) and a disclaimer that
   results come from the sandbox environment.
6. Tasks in category `performance` require a `passed` benchmark verdict to reach `Review`.

## Relevant components

- `Barc.Core.Validation.Benchmarks`; validation pipeline (BARC-076).

## Proposed approach

Implement the statistics with a fixed-seed bootstrap (deterministic for tests) in plain C#; no statistics
dependency. Keep parsers isolated and size-limited.

## Expected artifacts

- Benchmark step runner, BenchmarkDotNet JSON parser, generic sample format schema, decision function.

## Acceptance criteria

- [ ] Synthetic samples with a clear 20% improvement are accepted; identical distributions are `not_demonstrated`.
- [ ] A 2% improvement below the 5% default effect size is `not_demonstrated` even if statistically significant.
- [ ] Performance-category tasks without a passing benchmark verdict cannot enter `Review`.
- [ ] Decision results are deterministic for a given sample set.

## Required tests

- Decision function tests on synthetic distributions (improvement, regression, noise, outliers).
- Parser tests for BenchmarkDotNet export and generic format, including malformed input.

## Security considerations

Benchmark output is untrusted and can be fabricated by repository code; BARC verifies only that the repository's
own benchmark reports an improvement under controlled conditions. Bound run counts and time via the execution
governor ([BARC-046](BARC-046.md)) to avoid budget exhaustion.

## Documentation updates

- `docs/architecture/validation.md` — performance verification method and limitations.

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
