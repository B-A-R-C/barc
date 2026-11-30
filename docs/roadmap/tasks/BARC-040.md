---
id: BARC-040
title: "barc analyze: local deterministic analysis with findings report"
milestone: M3
priority: high
status: planned
dependencies: [BARC-034, BARC-027]
optional_dependencies: [BARC-035, BARC-036, BARC-037, BARC-038, BARC-039]
complexity: medium
risk: low
---

# BARC-040: barc analyze: local deterministic analysis with findings report

Milestone: [M3 — Repository Analysis](../roadmap.md#m3)

## Problem statement

Milestone M3 must be demonstrable: a maintainer should be able to run BARC locally on a repository and get a
deterministic findings report without any AI provider, credentials or side effects.

## Objective

Add `barc analyze`, which runs the deterministic analysis pipeline and writes a findings report.

## Detailed implementation requirements

1. `barc analyze [--repo <path>] [--commit <sha>] [--sarif <file>]... [--json] [--output <report.json>]
   [--markdown <summary.md>]`.
2. Steps: load and validate configuration (and policy if given) → snapshot ([BARC-026](BARC-026.md)) → read-only
   workspace ([BARC-031](BARC-031.md)) → inventory → detection → registered analyzers ([BARC-034](BARC-034.md))
   → report ([BARC-027](BARC-027.md)).
3. Persistence is optional in M3: without `--state`, findings are not stored and the report states
   "not persisted"; with `--state`, findings are recorded via the store (deduplication arrives in
   [BARC-060](BARC-060.md)).
4. Respect `capabilities.discovery: false` → exit `4` with message "discovery disabled by configuration".
5. Exit codes: `0` analysis completed (findings do not cause failure), `1` configuration invalid, `3` repository
   unreadable; `--fail-on <category|risk>` optionally returns `1` when matching findings exist (CI gating).
6. No network, no provider calls, no repository code execution (stated in `--help`).

## Relevant components

- `Barc.Cli.Commands.AnalyzeCommand`, analysis pipeline, reporting.

## Proposed approach

Thin command over a reusable `AnalysisRunner` service that [BARC-062](BARC-062.md) and [BARC-090](BARC-090.md)
reuse.

## Expected artifacts

- Command, runner, end-to-end CLI test on a fixture repository, golden report.

## Acceptance criteria

- [ ] On the fixture repository, `barc analyze --json` output matches the golden report (ignoring timestamps/ids).
- [ ] Running twice produces identical findings (determinism).
- [ ] Discovery disabled → exit 4; invalid configuration → exit 1.
- [ ] `--markdown` output renders safely (escaping tests from BARC-027 apply).
- [ ] Test proves no outbound network (e.g. run with an `HttpClient` factory that throws if used; no provider
      types registered).

## Required tests

- End-to-end CLI tests; determinism; exit codes; SARIF input passthrough.

## Security considerations

This is the first command that reads arbitrary repositories; all workspace controls from BARC-031 apply. The
command must be safe to run on an untrusted clone on a developer machine.

## Documentation updates

- `docs/reference/cli.md`, `docs/product/vision.md` feature status, `README.md` status table,
  `docs/development/getting-started.md` (try it locally).

## Dependencies

- **Blocking** (must be done first):
  - [BARC-034](BARC-034.md) — Analyzer extension contract and deterministic analyzer pipeline
  - [BARC-027](BARC-027.md) — Run report model, JSON schema and Markdown rendering
- **Optional** (useful, not required):
  - [BARC-035](BARC-035.md) — Analyzer: work-item markers (TODO, FIXME, HACK)
  - [BARC-036](BARC-036.md) — Analyzer: language-agnostic duplicate code detection
  - [BARC-037](BARC-037.md) — Analyzer: offline dependency manifest inventory
  - [BARC-038](BARC-038.md) — Analyzer: documentation integrity
  - [BARC-039](BARC-039.md) — SARIF ingestion of existing tool results as findings

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
- `IMPLEMENTATION_STATUS.md` lists `barc analyze` as implemented only after the end-to-end test passes in CI.
