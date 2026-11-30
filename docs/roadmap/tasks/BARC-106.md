---
id: BARC-106
title: "Large-repository performance and resource profiling"
milestone: M11
priority: medium
status: planned
dependencies: [BARC-090]
optional_dependencies: []
complexity: medium
risk: low
---

# BARC-106: Large-repository performance and resource profiling

Milestone: [M11 — Production Hardening](../roadmap.md#m11)

## Problem statement

Real repositories are large (hundreds of thousands of files, multi-GB histories, monorepos). Without measurement,
analysis passes, inventories and prompts may become slow, memory-hungry or expensive.

## Objective

Measure BARC's resource usage on representative large repositories, set documented budgets for time and memory,
and fix the bottlenecks that exceed them.

## Detailed implementation requirements

1. Define a reference set of public repositories (sizes: ~1k, ~50k, ~300k files; one monorepo) pinned to specific
   commits, recorded in `tests/perf/repositories.yaml`.
2. Measure per stage: wall-clock, peak working set, allocations, file system reads, tokens estimated per run.
3. Establish targets (initial proposals, to be confirmed by measurement): file inventory of 300k files < 60 s and
   < 1 GiB peak memory; deterministic analysis pass scales linearly with file count.
4. Use BenchmarkDotNet for micro-benchmarks of hot paths (glob matching, fingerprinting, duplication detection) —
   test-only dependency justified in this task.
5. Report real measured numbers only; no estimates presented as measurements.
6. Add regression guards for micro-benchmarks (thresholds with tolerance) run on schedule.

## Relevant components

- `tests/Barc.Benchmarks` (new), inventory (BARC-032), analyzers (BARC-034..039), orchestrator (BARC-090).

## Proposed approach

Profile first (dotnet-trace/dotnet-counters), then optimize only measured hot spots; record before/after numbers in
the task's results document.

## Expected artifacts

- Benchmark project, reference repository list, `docs/operations/deployment.md` sizing section with measured data.

## Acceptance criteria

- [ ] Measurements recorded for all reference repositories with machine description.
- [ ] Every stage exceeding its target has a fix or a tracked follow-up task.
- [ ] Sizing guidance in documentation cites the measured data and environment.

## Required tests

- Benchmarks for glob matching, fingerprinting and inventory; scheduled regression check.

## Security considerations

- Reference repositories are cloned read-only; no BARC execution capabilities are enabled during profiling.

## Documentation updates

- `docs/operations/deployment.md` (sizing), `docs/operations/troubleshooting.md` (performance issues).

## Dependencies

- **Blocking** (must be done first):
  - [BARC-090](BARC-090.md) — Run orchestrator: end-to-end pipeline with checkpoints and resume
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
