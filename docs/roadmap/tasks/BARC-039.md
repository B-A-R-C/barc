---
id: BARC-039
title: "SARIF ingestion of existing tool results as findings"
milestone: M3
priority: high
status: planned
dependencies: [BARC-034]
optional_dependencies: []
complexity: medium
risk: medium
---

# BARC-039: SARIF ingestion of existing tool results as findings

Milestone: [M3 — Repository Analysis](../roadmap.md#m3)

## Problem statement

Repositories already run analyzers (CodeQL, Roslyn analyzers, ESLint, Semgrep) that emit SARIF. Re-deriving those
results with AI is wasteful; ingesting them turns existing deterministic evidence into BARC findings.

## Objective

Ingest SARIF 2.1.0 files as findings with stable fingerprints and correct provenance.

## Detailed implementation requirements

1. Input: SARIF files supplied by path (`barc analyze --sarif <file>`, repeatable) or found under configured
   artifact paths; never fetched from the network by this task.
2. Parse SARIF 2.1.0 with `System.Text.Json` into a minimal internal model (runs, tool driver/rules, results,
   locations, partialFingerprints, level/kind, suppressions).
3. Mapping: `producer = sarif:<tool.driver.name>/<ruleId>`; category from a mapping table (security tags,
   `problem.severity`, tool-specific defaults), fallback `correctness`; confidence `High` for tools marked
   deterministic in the mapping, `Medium` otherwise; risk derived from level/security-severity conservatively.
4. Fingerprint evidence key prefers SARIF `partialFingerprints`/`fingerprints`, else rule id + normalized snippet.
5. Respect SARIF `suppressions` (accepted/underReview) by skipping or flagging.
6. Paths: map `artifactLocation.uri` (+ `uriBaseId`) to `RepositoryPath`; results outside the repository are
   dropped with a diagnostic.
7. Limits: max file size (50 MiB), max results (100k) per file.

## Relevant components

- `Barc.Core.Analysis.Sarif` (parser, mapper) exposed as an `IAnalyzer`.

## Proposed approach

Streaming parse with `Utf8JsonReader` for large files; mapping table as data with tests per tool profile.

## Expected artifacts

- Parser, mapper, mapping table, fixtures (CodeQL, Roslyn, ESLint-style samples created for tests).

## Acceptance criteria

- [ ] Fixture SARIF files from three tool styles map to expected findings.
- [ ] Results with paths escaping the repository are dropped.
- [ ] Suppressed results are not reported as open findings.
- [ ] Re-ingesting the same SARIF after line shifts yields identical fingerprints when partialFingerprints exist.
- [ ] Oversized and malformed SARIF produce diagnostics, not crashes.

## Required tests

- Fixture mapping tests; path escape test; suppression test; streaming large-file test; fuzz seed added for
  [BARC-104](BARC-104.md).

## Security considerations

SARIF is produced by tools that processed untrusted code and may itself be attacker-influenced (messages with
injection text, malicious URIs). Treat all text as untrusted data; validate URIs strictly.

## Documentation updates

- `docs/architecture/discovery-and-planning.md`, `docs/operations/github-actions.md` (feeding CodeQL results).

## Dependencies

- **Blocking** (must be done first):
  - [BARC-034](BARC-034.md) — Analyzer extension contract and deterministic analyzer pipeline
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
