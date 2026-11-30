---
id: BARC-038
title: "Analyzer: documentation integrity"
milestone: M3
priority: low
status: planned
dependencies: [BARC-034]
optional_dependencies: []
complexity: small
risk: low
---

# BARC-038: Analyzer: documentation integrity

Milestone: [M3 — Repository Analysis](../roadmap.md#m3)

## Problem statement

Documentation drift (broken links, missing essential files) is common, low-risk to fix and verifiable — an ideal
early task type for autonomous improvement.

## Objective

Implement `barc.docs`, a deterministic documentation integrity analyzer.

## Detailed implementation requirements

1. Check Markdown files (`Documentation` classification) for relative links and image references whose targets do
   not exist in the inventory, including `#anchor` fragments resolved against GitHub-style heading slugs and
   explicit `<a id>` anchors.
2. Report missing essentials at the repository root when absent: `README`, `LICENSE`, `SECURITY` policy,
   `CONTRIBUTING` (configurable list).
3. External links are **not** checked (no network); they are counted only.
4. Category `documentation`, risk `Low`, confidence `High`.
5. Evidence key: link target + source path (so the same broken link in two files yields two findings).

## Relevant components

- `Barc.Core.Analysis.Analyzers.Documentation`.

## Proposed approach

Lightweight Markdown link extraction (inline links, reference links, images) ignoring fenced code blocks; slug
algorithm matching GitHub's documented behavior (verify at implementation time).

## Expected artifacts

- Analyzer and fixtures. Optionally reuse in BARC's own repository consistency tests.

## Acceptance criteria

- [ ] Broken file links and broken anchors are reported; links inside code fences are ignored.
- [ ] Running on BARC's own `docs/` yields zero findings (or every finding is a real defect fixed in the PR).
- [ ] No network access.

## Required tests

- Fixture with valid/broken links, anchors, reference-style links, code fences; contract tests.

## Security considerations

None beyond untrusted text handling; do not render link targets as clickable in reports unless relative.

## Documentation updates

- `docs/architecture/discovery-and-planning.md`.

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
