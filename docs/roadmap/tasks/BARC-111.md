---
id: BARC-111
title: "Public surface freeze: configuration, CLI, report formats and extension contracts"
milestone: M12
priority: critical
status: planned
dependencies: [BARC-016, BARC-109]
optional_dependencies: []
complexity: medium
risk: medium
---

# BARC-111: Public surface freeze: configuration, CLI, report formats and extension contracts

Milestone: [M12 — First Stable Release](../roadmap.md#m12)

## Problem statement

Before 1.0, configuration keys, CLI commands and exit codes, JSON report formats, trailers and extension contracts
have evolved freely. After 1.0, semantic versioning promises stability; that promise is only meaningful if the
public surface is explicitly enumerated and frozen.

## Objective

Inventory the complete public surface, resolve inconsistencies, freeze it for 1.0, and add automated checks that
detect unintended breaking changes.

## Detailed implementation requirements

1. Enumerate the surface in `docs/governance/release-and-versioning.md#public-surface`: configuration schema
   versions and keys; central policy keys; CLI commands, options, exit codes; JSON output schemas (`schema_version`
   per document); run report schema; diagnostic codes; commit/PR trailers (`Barc-Task:`, `Barc-Fingerprint:`);
   finding fingerprint version; extension contracts (analyzer, provider, review, platform ports); environment variables.
2. Mark each element `stable`, `experimental` (opt-in, may change in minors) or `internal` (no guarantees).
3. Ensure migration ([BARC-016](BARC-016.md)) covers all pre-1.0 configuration versions still in use, or document
   their removal.
4. Add API compatibility checks: public .NET API baseline (e.g. package validation / API compatibility tooling for
   extension assemblies), JSON schema snapshot tests, CLI help snapshot tests, diagnostic code registry test
   (no code reused with a different meaning).
5. Remove or rename anything inconsistent *before* freezing, with migration notes.

## Relevant components

- All assemblies' public APIs; `schemas/`; `Barc.Cli`; `docs/governance/`.

## Proposed approach

Generate inventories from code where possible (command tree, schemas, diagnostic codes) and diff them against
committed baselines in CI.

## Expected artifacts

- Public surface inventory document, baseline files, compatibility tests in CI.

## Acceptance criteria

- [ ] Every public element is listed and classified.
- [ ] CI fails on an unclassified change to CLI help, JSON schemas, diagnostic codes or public extension APIs.
- [ ] Migration from every supported pre-1.0 configuration version is tested.
- [ ] Breaking changes made during the freeze are listed in `CHANGELOG.md` with migration notes.

## Required tests

- Snapshot tests for CLI help and schemas; API baseline check; diagnostic code registry uniqueness test.

## Security considerations

- Stability must not freeze insecure defaults; any default flagged by [BARC-109](BARC-109.md) is changed before freeze.

## Documentation updates

- `docs/governance/release-and-versioning.md`, `docs/reference/cli.md`, `docs/operations/configuration-reference.md`,
  `CHANGELOG.md`.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-016](BARC-016.md) — Configuration schema evolution: version negotiation and migration framework
  - [BARC-109](BARC-109.md) — External security review and threat-model verification
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
