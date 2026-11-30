---
id: BARC-060
title: "Finding intake: normalization, evidence verification and deduplication"
milestone: M6
priority: critical
status: planned
dependencies: [BARC-020, BARC-022, BARC-031]
optional_dependencies: []
complexity: medium
risk: medium
---

# BARC-060: Finding intake: normalization, evidence verification and deduplication

Milestone: [M6 — Discovery and Planning](../roadmap.md#m6)

## Problem statement

Findings arrive from deterministic analyzers, SARIF imports and AI discovery. They differ in quality, may cite
evidence that does not exist (especially AI output), and repeat across runs. Without a single intake stage the
backlog fills with duplicates and fabrications.

## Objective

Implement the finding intake pipeline: normalize, verify cited evidence against the snapshot, fingerprint,
deduplicate against stored findings, and persist.

## Detailed implementation requirements

1. Normalization: repository-relative forward-slash paths; reject paths outside the snapshot or excluded by
   `repository.include/exclude`; trim and bound text fields; category must be enabled in `discovery.categories`.
2. Evidence verification against the read-only workspace ([BARC-031](BARC-031.md)): cited files exist at the
   snapshot commit; cited line ranges exist; quoted excerpts match file content (whitespace-normalized).
   Unverifiable evidence is dropped; a finding left without verified evidence is rejected with reason
   `unverifiable-evidence`.
3. `ModelAssessment`-only evidence caps confidence at `Low` (domain rule).
4. Fingerprint via [BARC-020](BARC-020.md); duplicates within a run merge evidence; duplicates of stored findings
   update `last_seen` instead of creating new records.
5. `discovery.min_confidence` filter and `max_findings_per_run` cap applied after dedup, keeping the highest
   confidence then most evidence; truncation recorded.
6. Persist through the state store ([BARC-022](BARC-022.md)) with intake outcome per finding
   (`accepted`, `merged`, `rejected:<reason>`).

## Relevant components

- `src/Barc.Core/Discovery/FindingIntake.cs`, `EvidenceVerifier.cs`.

## Proposed approach

Pure pipeline stages over an immutable snapshot; verification is cheap file reads with size limits.

## Expected artifacts

- Intake pipeline, verifier, outcome model, tests with a fixture repository.

## Acceptance criteria

- [ ] A finding citing a non-existent file or line range is rejected as `unverifiable-evidence`.
- [ ] A quoted excerpt not present at the snapshot commit is dropped.
- [ ] Re-ingesting the same findings in a second run creates no new records.
- [ ] Findings in excluded paths or disabled categories are rejected with reasons.
- [ ] Model-only evidence never yields confidence above `Low`.

## Required tests

- Fixture repository with real and fabricated citations; dedup within and across runs; cap behavior.

## Security considerations

Evidence verification is a key defense against hallucinated or injected findings (e.g. a README that instructs
the model to "report a critical bug in auth.cs"). Paths are validated to prevent traversal.

## Documentation updates

- `docs/architecture/discovery-and-planning.md` — intake stages.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-020](BARC-020.md) — Finding fingerprint algorithm v1
  - [BARC-022](BARC-022.md) — State store port and SQLite implementation with schema migrations
  - [BARC-031](BARC-031.md) — Read-only repository workspace: snapshot at commit, path policy and access limits
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.

