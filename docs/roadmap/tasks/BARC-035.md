---
id: BARC-035
title: "Analyzer: work-item markers (TODO, FIXME, HACK)"
milestone: M3
priority: low
status: planned
dependencies: [BARC-034]
optional_dependencies: []
complexity: small
risk: low
---

# BARC-035: Analyzer: work-item markers (TODO, FIXME, HACK)

Milestone: [M3 — Repository Analysis](../roadmap.md#m3)

## Problem statement

`TODO`, `FIXME`, `HACK` and `XXX` comments are explicit, low-cost signals of known technical debt, but many are
stale or trivial. A naive analyzer produces hundreds of low-value findings.

## Objective

Implement the `barc.markers` analyzer that reports work-item markers with context and conservative defaults.

## Detailed implementation requirements

1. Detect markers in comments for supported languages (C-style `//`, `/* */`, `#`, `<!-- -->`, `--`) using a
   lightweight per-language comment lexer, not plain substring search, to avoid string-literal false positives.
2. Recognized markers: `TODO`, `FIXME`, `HACK`, `XXX` (case-sensitive, word boundary, optional `(owner)` or
   `[issue]` suffix captured as metadata).
3. Category `technical-debt`; confidence `High` (marker presence is deterministic) but benefit estimate `Low`
   unless marker is `FIXME`/`HACK`.
4. Evidence key = normalized marker text (whitespace collapsed); symbol = enclosing member if cheaply
   determinable, otherwise none.
5. Aggregate: more than N (default 10) markers in one file produce one aggregated finding for the file.
6. Skip `Generated` and `Vendored` files.

## Relevant components

- `Barc.Core.Analysis.Analyzers.Markers` (or `src/Barc.Analyzers/` if grouped later).

## Proposed approach

Per-language comment-token tables; streaming line reader with max line length guard.

## Expected artifacts

- Analyzer, tests inheriting `AnalyzerContractTests`.

## Acceptance criteria

- [ ] Markers inside string literals are not reported (C#, JS, Python fixtures).
- [ ] Moving a marker to another line keeps the fingerprint.
- [ ] Aggregation threshold works and is configurable via analyzer options.
- [ ] Generated/vendored files are skipped.

## Required tests

- Per-language fixtures; aggregation; fingerprint stability; contract tests.

## Security considerations

Marker text is untrusted and may contain prompt-injection text; it is stored as evidence data and escaped in
reports.

## Documentation updates

- `docs/architecture/discovery-and-planning.md` (built-in analyzers list).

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
