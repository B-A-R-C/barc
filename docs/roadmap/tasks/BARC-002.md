---
id: BARC-002
title: ".NET solution, shared build settings, analyzers and central package management"
milestone: M0
priority: high
status: done
dependencies: [BARC-001]
optional_dependencies: []
complexity: small
risk: low
---

# BARC-002: .NET solution, shared build settings, analyzers and central package management

Milestone: [M0 — Project Foundation](../roadmap.md#m0)

## Problem statement

Without shared build settings, analyzers and dependency controls, code quality and supply-chain hygiene depend on each contributor.

## Objective

Create a .NET solution with strict, centrally managed build and dependency settings.

## Detailed implementation requirements

1. `Barc.slnx` with `src/` and `tests/` folders.
2. `global.json` pinning SDK 11.0.100 (`rollForward: latestFeature`) and selecting Microsoft.Testing.Platform.
3. `Directory.Build.props`: `net11.0`, nullable, warnings as errors, `AnalysisLevel=latest-recommended`, code style enforced in build, XML docs, deterministic build, lock files, locked restore in CI, invariant globalization, version 0.1.0-alpha.0.
4. `Directory.Packages.props` with central package management and transitive pinning; each package justified.
5. `nuget.config` with package source mapping to nuget.org only.
6. `.editorconfig` with naming and style rules enforced as errors.

## Relevant components

`Barc.slnx`, `global.json`, `Directory.Build.props`, `Directory.Packages.props`, `nuget.config`, `.editorconfig` — see [ADR-0003](../../decisions/0003-dotnet-platform-and-assembly-layout.md), [ADR-0004](../../decisions/0004-dependency-and-supply-chain-policy.md).

## Proposed approach

Three production projects (`Barc.Core`, `Barc.Configuration`, `Barc.Cli`) and one test project each; no project without a dependency- or trust-based justification.

## Expected artifacts

- Solution and build configuration files
- `packages.lock.json` per project

## Acceptance criteria

- [x] `dotnet build Barc.slnx -c Release` succeeds with 0 warnings.
- [x] `CI=true dotnet restore` succeeds in locked mode.
- [x] `dotnet format Barc.slnx --verify-no-changes` exits 0.
- [x] `Barc.Core` has no package references.

## Required tests

- Build, format and locked restore executed locally (Linux) and in CI (BARC-006).

## Security considerations

Lock files and source mapping reduce dependency confusion and drift; every new dependency requires review.

## Documentation updates

- `docs/development/getting-started.md`, `docs/development/coding-conventions.md`, `docs/development/project-structure.md`.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-001](BARC-001.md) — Repository skeleton, licensing and governance documents
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
