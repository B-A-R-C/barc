---
id: BARC-033
title: "Language and build-system detection"
milestone: M3
priority: medium
status: planned
dependencies: [BARC-032]
optional_dependencies: []
complexity: small
risk: low
---

# BARC-033: Language and build-system detection

Milestone: [M3 — Repository Analysis](../roadmap.md#m3)

## Problem statement

Discovery prompts, analyzer selection, `config init` suggestions and validation defaults depend on knowing which
languages and build systems a repository uses.

## Objective

Detect languages and build systems deterministically from the file inventory, without executing anything.

## Detailed implementation requirements

1. Language detection by extension and well-known filenames (table-driven, extensible), weighted by bytes of
   `Source` files; output percentages rounded to 0.1.
2. Build-system detection by marker files: `*.sln`/`*.slnx`/`*.csproj` (dotnet), `package.json` (+ lock file type:
   npm/yarn/pnpm), `pyproject.toml`/`setup.py` (python), `go.mod`, `Cargo.toml`, `pom.xml`, `build.gradle(.kts)`,
   `CMakeLists.txt`, `Makefile`.
3. Each detection includes evidence (marker paths). Multiple build systems and monorepos are supported (marker
   location yields a project root list).
4. Suggested commands (for [BARC-017](BARC-017.md)) are data in a table, never executed, and flagged
   "suggestion — requires maintainer review".

## Relevant components

- `Barc.Core.Analysis.Detection`, inventory from [BARC-032](BARC-032.md).

## Proposed approach

Pure functions over the inventory; rules in a static table with tests per rule.

## Expected artifacts

- Detector, rules table, tests, report section.

## Acceptance criteria

- [ ] Fixture repositories for dotnet, node, python and a mixed monorepo produce expected detection results.
- [ ] Detection reads no file contents beyond the inventory metadata, except `package.json` parsed as JSON data
      with size limit (to detect workspaces) — documented.
- [ ] Results are deterministic.

## Required tests

- Per-build-system fixtures; monorepo fixture; malformed `package.json` handled without exception.

## Security considerations

Never run package managers or build tools for detection. Parsing manifests treats them as untrusted data with
size limits.

## Documentation updates

- `docs/architecture/discovery-and-planning.md`, `docs/development/extension-development.md` (adding rules).

## Dependencies

- **Blocking** (must be done first):
  - [BARC-032](BARC-032.md) — File inventory: ignore rules, binary and generated file detection, size limits
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
