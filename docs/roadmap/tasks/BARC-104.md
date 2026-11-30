---
id: BARC-104
title: "Fuzzing of parsers: configuration, SARIF and model output"
milestone: M11
priority: medium
status: planned
dependencies: [BARC-019, BARC-039, BARC-058]
optional_dependencies: []
complexity: medium
risk: low
---

# BARC-104: Fuzzing of parsers: configuration, SARIF and model output

Milestone: [M11 — Production Hardening](../roadmap.md#m11)

## Problem statement

BARC parses several untrusted formats: repository YAML configuration, task files, SARIF from external tools, model
structured output and platform payloads. Unit and corpus tests cover known cases; fuzzing finds the unknown ones
(crashes, hangs, unbounded allocation).

## Objective

Add coverage-guided or property-based fuzzing for every untrusted parser, with time-boxed CI runs and a persisted
crash corpus.

## Detailed implementation requirements

1. Targets: `ConfigurationLoader.LoadBytes`, task-file loader ([BARC-012](BARC-012.md)), SARIF ingestion
   ([BARC-039](BARC-039.md)), model output validation ([BARC-058](BARC-058.md)), normalized trigger parsing.
2. Invariant per target: no unhandled exception (only typed diagnostics), bounded time (e.g. < 1 s per input),
   bounded memory (input-size-proportional), deterministic diagnostics for identical input.
3. Tooling: evaluate SharpFuzz (libFuzzer/AFL) vs. property-based generation; choose with a short ADR if a new
   dependency is added (test-only).
4. Seed corpora from existing tests and the hostile-input corpus ([BARC-019](BARC-019.md)).
5. CI: short run (e.g. 5 min per target) on schedule, not on every PR; long runs documented for releases.
6. Every crash found becomes a regression test before the fix is merged.

## Relevant components

- `tests/Barc.Fuzzing` (new), parsers in `Barc.Configuration` and future ingestion code.

## Proposed approach

Wrap each parser in a harness that converts bytes → parser call → asserts invariants; reuse the same harnesses for
property tests so they also run in normal CI quickly.

## Expected artifacts

- Fuzz harnesses, seed corpora, scheduled workflow, short ADR if a new test dependency is introduced.

## Acceptance criteria

- [ ] Harnesses exist for all listed targets.
- [ ] Each target ran ≥ 1 hour cumulatively with no open crashes before 0.9.
- [ ] Regression tests exist for every crash found.
- [ ] Scheduled fuzz workflow uses read-only permissions and no secrets.

## Required tests

- Harness self-tests with known-bad seeds (e.g. deep nesting, alias bombs) to prove the harness detects violations.

## Security considerations

- Fuzz workflows must never run with secrets and never on fork-provided code in a privileged context.

## Documentation updates

- `docs/development/getting-started.md` (running fuzzers).
- `docs/security/threat-model.md` (parser hardening).

## Dependencies

- **Blocking** (must be done first):
  - [BARC-019](BARC-019.md) — Hostile-input corpus and fuzzing harness for configuration parsing
  - [BARC-039](BARC-039.md) — SARIF ingestion of existing tool results as findings
  - [BARC-058](BARC-058.md) — Structured output enforcement and validation of model responses
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
