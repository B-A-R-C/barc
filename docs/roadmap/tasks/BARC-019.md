---
id: BARC-019
title: "Hostile-input corpus and fuzzing harness for configuration parsing"
milestone: M1
priority: medium
status: planned
dependencies: [BARC-004]
optional_dependencies: []
complexity: medium
risk: low
---

# BARC-019: Hostile-input corpus and fuzzing harness for configuration parsing

Milestone: [M1 — Configuration, Policy and CLI](../roadmap.md#m1)

## Problem statement

Configuration parsing processes attacker-controllable files. ``YamlSecurityTests`` cover known constructs, but
there is no systematic corpus or fuzzing to find crashes, hangs or bypasses in the scanner + YamlDotNet + validator
pipeline.

## Objective

Build a hostile-input corpus and a coverage-guided fuzzing harness for configuration loading, runnable locally and
in a scheduled CI job.

## Detailed implementation requirements

1. Corpus directory `tests/corpus/config/` with categories: `valid/`, `invalid/` (each with expected diagnostic
   code in a sidecar `.expected` file), `hostile/` (deep nesting, huge scalars, many keys, unicode tricks such as
   RTL overrides and homoglyph keys, NUL bytes, CRLF/CR line endings, YAML 1.1 booleans like `yes`/`on`).
2. Invariant test over the whole corpus: `ConfigurationLoader.LoadBytes` never throws, returns within 2 s per
   input, and never returns `IsValid == true` with error diagnostics.
3. Fuzz harness project `tests/Barc.Fuzz/` using SharpFuzz (dependency **test/fuzz-only**, justified in
   `Directory.Packages.props`) targeting `LoadBytes`; document how to run with libFuzzer locally.
4. Scheduled workflow (weekly, manual dispatch) runs the fuzzer for a bounded time and uploads crashes as
   artifacts; never runs on pull requests from forks.
5. Every crash found becomes a corpus entry plus a regression test.

## Relevant components

- `tests/Barc.Configuration.Tests/CorpusTests.cs`, `tests/Barc.Fuzz/`, `.github/workflows/fuzz.yml`.

## Proposed approach

Start with the corpus invariant test (cheap, runs in every CI). Add fuzzing as a separate, non-blocking job.
Seed the fuzzer from `tests/corpus/config/valid` and the examples.

## Expected artifacts

- Corpus (≥ 50 files), corpus test, fuzz project, workflow, `docs/development/getting-started.md` section.

## Acceptance criteria

- [ ] Corpus test runs in standard CI and passes.
- [ ] Each `invalid/` file asserts its expected diagnostic code.
- [ ] YAML 1.1 boolean spellings (`yes`, `on`) for boolean keys are rejected, not coerced (verify current
      YamlDotNet behavior and pin it).
- [ ] Fuzz workflow uses `permissions: contents: read`, SHA-pinned actions and a time limit.
- [ ] Fuzz project is excluded from the default solution build or builds without extra native tooling.

## Required tests

- Corpus invariant theory; timeout guard per input; regression tests for any findings.

## Security considerations

Fuzzer artifacts may contain malicious inputs; store them only as CI artifacts with short retention. Keep the fuzz
dependency out of production assemblies.

## Documentation updates

- `docs/development/getting-started.md` (running the fuzzer), `docs/security/threat-model.md` (configuration
  parsing controls), `Directory.Packages.props` justification comment.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-004](BARC-004.md) — Repository configuration schema v1, loader and validator
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
