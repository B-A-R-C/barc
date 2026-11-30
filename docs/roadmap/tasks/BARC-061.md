---
id: BARC-061
title: "Suppression memory: rejected fingerprints, cooldowns and maintainer suppressions"
milestone: M6
priority: high
status: planned
dependencies: [BARC-060]
optional_dependencies: []
complexity: small
risk: low
---

# BARC-061: Suppression memory: rejected fingerprints, cooldowns and maintainer suppressions

Milestone: [M6 — Discovery and Planning](../roadmap.md#m6)

## Problem statement

If maintainers reject a proposal, BARC must not propose it again next week. Maintainers also need to suppress
findings they consider noise, with an audit trail.

## Objective

Persist suppression memory keyed by fingerprint and consult it during intake and selection.

## Detailed implementation requirements

1. Suppression record: fingerprint, reason (`rejected-proposal`, `maintainer-suppressed`, `superseded`), actor,
   created at, expires at (from `discovery.rejection_cooldown`, or `never` for maintainer suppression), link to
   task/proposal.
2. Rejection of a task ([BARC-021](BARC-021.md) transitions) automatically creates suppressions for its findings.
3. Intake marks suppressed findings as `suppressed` (still recorded as seen, not surfaced as tasks).
4. Maintainer suppression via a reviewed file `.barc/suppressions.yaml` (fingerprint + reason; validated, read
   from default branch only) and via `barc state suppress` (operator, local store).
5. Expired suppressions re-enable the fingerprint; re-surfaced findings carry "previously rejected on <date>".
6. Fingerprint algorithm version changes keep old suppressions effective via a mapping table where possible;
   otherwise they are reported as orphaned.

## Relevant components

- `src/Barc.Core/Discovery/Suppression*.cs`; state store; configuration loader for the suppression file.

## Proposed approach

Small table plus lookups; reuse the YAML safety pipeline for the file.

## Expected artifacts

- Model, store schema, file schema `schemas/barc-suppressions.v1.schema.json`, tests.

## Acceptance criteria

- [ ] A rejected task's fingerprints are suppressed until cooldown expiry (fake clock).
- [ ] A suppression file entry with an invalid fingerprint fails validation with location.
- [ ] Suppressions from a PR branch are ignored; only default branch content is read.

## Required tests

- Creation on rejection, expiry, file validation, orphan reporting on algorithm change.

## Security considerations

Suppressions can hide real issues; only default-branch, reviewed files count, and all suppressions are listed in
run reports so they stay visible.

## Documentation updates

- `docs/architecture/discovery-and-planning.md` — suppression memory.
- `docs/operations/configuration-reference.md` — `.barc/suppressions.yaml`.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-060](BARC-060.md) — Finding intake: normalization, evidence verification and deduplication
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.

