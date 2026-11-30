---
id: BARC-037
title: "Analyzer: offline dependency manifest inventory"
milestone: M3
priority: medium
status: planned
dependencies: [BARC-034, BARC-033]
optional_dependencies: []
complexity: medium
risk: low
---

# BARC-037: Analyzer: offline dependency manifest inventory

Milestone: [M3 — Repository Analysis](../roadmap.md#m3)

## Problem statement

Dependency awareness underpins reactive dependency/security workflows ([BARC-096](BARC-096.md)) and findings like
"unpinned dependency" or "duplicate dependency versions". The inventory must be built without network access or
running package managers.

## Objective

Implement `barc.dependencies`: an offline inventory of declared dependencies from manifests and lock files.

## Detailed implementation requirements

1. Parsers (data-only, size-limited) for: `*.csproj`/`Directory.Packages.props`/`packages.lock.json` (NuGet),
   `package.json` + `package-lock.json` (npm), `pyproject.toml`/`requirements*.txt` (Python), `go.mod`,
   `Cargo.toml`/`Cargo.lock`.
2. Output model `DependencyInventory`: ecosystem, package id, declared range, resolved version (if lock file),
   manifest path, scope (runtime/dev/test when determinable).
3. Findings (category `dependencies`): missing lock file for an ecosystem that supports one; same package resolved
   to multiple versions; floating/unbounded version ranges; manifest/lock inconsistency.
4. XML parsing with DTD processing disabled and `XmlResolver = null`; JSON with depth limits; TOML via a minimal
   internal parser for the subset needed or an approved dependency (decide and justify).
5. No vulnerability data in this task (advisories come later via documented sources).

## Relevant components

- `Barc.Core.Analysis.Analyzers.Dependencies`, detection from [BARC-033](BARC-033.md).

## Proposed approach

One parser per ecosystem behind `IManifestParser`; analyzer composes inventory and emits findings.

## Expected artifacts

- Parsers, inventory model, analyzer, fixtures per ecosystem.

## Acceptance criteria

- [ ] Fixtures for each ecosystem produce the expected inventory.
- [ ] XML external entity fixture does not resolve the entity (XXE test).
- [ ] Analyzer performs no network access (verified by design: no HTTP types referenced; architecture test).
- [ ] Malformed manifests produce diagnostics, not crashes.

## Required tests

- Per-ecosystem fixtures; XXE; deep JSON; malformed inputs; contract tests.

## Security considerations

Manifests are attacker-controlled; parsers must be hardened (XXE, billion laughs in XML, deep nesting). Never
execute install scripts or resolve packages.

## Documentation updates

- `docs/architecture/discovery-and-planning.md`, `docs/security/threat-model.md` (manifest parsing).

## Dependencies

- **Blocking** (must be done first):
  - [BARC-034](BARC-034.md) — Analyzer extension contract and deterministic analyzer pipeline
  - [BARC-033](BARC-033.md) — Language and build-system detection
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
