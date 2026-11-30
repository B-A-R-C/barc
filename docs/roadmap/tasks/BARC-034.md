---
id: BARC-034
title: "Analyzer extension contract and deterministic analyzer pipeline"
milestone: M3
priority: critical
status: planned
dependencies: [BARC-032, BARC-020]
optional_dependencies: [BARC-033]
complexity: medium
risk: medium
---

# BARC-034: Analyzer extension contract and deterministic analyzer pipeline

Milestone: [M3 — Repository Analysis](../roadmap.md#m3)

## Problem statement

Deterministic analyzers (markers, duplication, dependencies, documentation, SARIF import) are the cheapest and
most trustworthy source of findings. They need a common contract so they can be added independently, produce
well-formed findings, and be bounded in resources.

## Objective

Define the analyzer extension contract and a pipeline that runs analyzers over the workspace and produces
validated `Finding`s.

## Detailed implementation requirements

1. `IAnalyzer { AnalyzerDescriptor Descriptor; IAsyncEnumerable<AnalyzerResult> AnalyzeAsync(AnalysisContext, CancellationToken) }`.
   `AnalyzerDescriptor`: id (kebab, namespaced e.g. `barc.markers`), version, categories produced, supported
   classifications/languages, determinism flag (must be `true` for built-ins).
2. `AnalysisContext`: read-only workspace, inventory, detection results, effective discovery settings, a clock,
   and a per-analyzer budget (max findings, max bytes read, wall-clock timeout).
3. `AnalyzerResult` → pipeline converts into `Finding` using [BARC-020](BARC-020.md) fingerprints, requiring
   evidence (≥ 1), category in the analyzer's declared set, locations inside the inventory.
4. Malformed results are dropped with a diagnostic; an analyzer exceeding its budget is cancelled and reported,
   other analyzers continue.
5. Analyzers run sequentially by default, optionally with bounded parallelism (`max_concurrent_analyzers`, default 2);
   output order is deterministic (sorted by fingerprint).
6. Registration is explicit (list in composition root); no assembly scanning or dynamic loading in v1.
7. Built-in analyzers have confidence `High` only when their evidence is deterministic tool output.

## Relevant components

- `Barc.Core.Analysis` (contract, pipeline), consumers [BARC-035](BARC-035.md)–[BARC-040](BARC-040.md).

## Proposed approach

Implement the pipeline with a test analyzer emitting good and malformed results; publish an
`AnalyzerContractTests<T>` base class that every analyzer's tests inherit.

## Expected artifacts

- Contract types, pipeline, contract test base class, extension docs.

## Acceptance criteria

- [ ] Findings without evidence, with undeclared categories or out-of-inventory locations are dropped and reported.
- [ ] A hanging analyzer is cancelled at its timeout; others complete.
- [ ] Two runs over the same snapshot produce byte-identical finding lists (excluding `FindingId`).
- [ ] `max_findings_per_run` from configuration is enforced across analyzers.

## Required tests

- Pipeline tests with fake analyzers (good, malformed, slow, throwing); determinism test; contract base class.

## Security considerations

Analyzers run in the controller and must never execute repository code; the contract gives them no process or
network access. Third-party analyzer plugins (dynamic loading) are out of scope until a plugin trust model exists
(record in extensibility docs).

## Documentation updates

- `docs/development/extension-development.md` (writing an analyzer), `docs/architecture/extensibility.md`,
  `docs/architecture/discovery-and-planning.md`.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-032](BARC-032.md) — File inventory: ignore rules, binary and generated file detection, size limits
  - [BARC-020](BARC-020.md) — Finding fingerprint algorithm v1
- **Optional** (useful, not required):
  - [BARC-033](BARC-033.md) — Language and build-system detection

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
