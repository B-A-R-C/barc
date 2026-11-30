---
id: BARC-036
title: "Analyzer: language-agnostic duplicate code detection"
milestone: M3
priority: medium
status: planned
dependencies: [BARC-034]
optional_dependencies: []
complexity: large
risk: low
---

# BARC-036: Analyzer: language-agnostic duplicate code detection

Milestone: [M3 — Repository Analysis](../roadmap.md#m3)

## Problem statement

Code duplication is a top proactive capability in the product vision, and it is expensive to find with an AI
model. A deterministic, language-agnostic detector gives high-confidence evidence cheaply.

## Objective

Implement the `barc.duplication` analyzer using token-based clone detection.

## Detailed implementation requirements

1. Tokenize source files with a generic lexer (identifiers, numbers, strings, operators; comments and whitespace
   dropped), with language-specific comment/string rules from a table.
2. Detect Type-1 and Type-2 clones (identical or identifier/literal-renamed) using normalized token sequences and
   rolling hashes (Rabin–Karp) over windows of `min_tokens` (default 100).
3. Merge overlapping matches into clone groups; report one finding per group with all locations, sorted.
4. Evidence: locations with line ranges at the analyzed commit, token count, normalized excerpt hash; evidence key
   = hash of the normalized token sequence (stable under renaming).
5. Exclude `Test` classification optionally (option `include_tests`, default false), always exclude
   `Generated`/`Vendored`.
6. Resource bounds: max tokens per file (500k), total memory guard; exceeding bounds skips files with a diagnostic.

## Relevant components

- `Barc.Core.Analysis.Analyzers.Duplication`.

## Proposed approach

Index window hashes in a dictionary from hash → occurrences; verify candidates by token comparison to eliminate
hash collisions before reporting.

## Expected artifacts

- Lexer, detector, tests, small benchmark (BenchmarkDotNet is **not** added; use a timed test with generous limit).

## Acceptance criteria

- [ ] Fixture with a renamed-variable clone is detected as one group with both locations.
- [ ] No false positives on a fixture with similar but structurally different code.
- [ ] Hash collisions cannot produce a reported clone (verification test with forced-collision hasher).
- [ ] 50k LOC synthetic corpus analyzed within 60 s on CI.
- [ ] Fingerprint stable when unrelated lines are added above a clone.

## Required tests

- Fixtures in C#, TypeScript, Python; collision test; performance test (tagged); contract tests.

## Security considerations

Pathological inputs (huge single-line files) must not exhaust memory; enforce bounds before tokenizing.

## Documentation updates

- `docs/architecture/discovery-and-planning.md` (duplication analyzer, limits).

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
