---
id: BARC-030
title: "Dependency injection composition root"
milestone: M2
priority: medium
status: planned
dependencies: [BARC-022]
optional_dependencies: []
complexity: small
risk: low
---

# BARC-030: Dependency injection composition root

Milestone: [M2 — Domain Core, Persistence and Audit](../roadmap.md#m2)

## Problem statement

ADR-0009 defers a DI container until a port has more than one production implementation. With the state store
([BARC-022](BARC-022.md)) and in-memory alternatives, plus upcoming providers, manual composition in `Barc.Cli`
will become error-prone, and module boundaries need automated enforcement.

## Objective

Introduce a single composition root using `Microsoft.Extensions.DependencyInjection` and architecture tests that
enforce assembly dependency rules.

## Detailed implementation requirements

1. Add `Microsoft.Extensions.DependencyInjection` (justify in `Directory.Packages.props`); only `Barc.Cli` (and
   future host executables) reference it. Library assemblies expose `IServiceCollection` extension methods only if
   they already depend on the abstractions package; otherwise composition stays in `Barc.Cli`.
2. `ServiceProvider` built with `ValidateOnBuild = true` and `ValidateScopes = true`.
3. Commands resolve services through a per-invocation scope; no static service locator.
4. Architecture tests (`tests/Barc.Architecture.Tests`, reflection over loaded assemblies, no extra package):
   `Barc.Core` references no NuGet packages and no other `Barc.*` assembly; `Barc.Configuration` references only
   Core (+ YamlDotNet); no assembly references `Barc.Cli`; provider/integration assemblies are not referenced by
   Core.
5. Existing CLI tests keep running in-process with test-specific service overrides.

## Relevant components

- `Barc.Cli` (composition root), new `tests/Barc.Architecture.Tests`.

## Proposed approach

Keep registrations explicit in one `ServiceRegistration.cs`; avoid assembly scanning.

## Expected artifacts

- Composition root, architecture test project, updated ADR-0003 consequences referenced in project-structure docs.

## Acceptance criteria

- [ ] `ValidateOnBuild` passes for the production registration.
- [ ] Architecture tests fail when a forbidden reference is added (demonstrated by a negative test using a
      synthetic assembly or by asserting against reference metadata).
- [ ] No behavior change in existing CLI tests.

## Required tests

- Composition validation test; architecture rule tests.

## Security considerations

Assembly boundary tests protect the trust model: e.g. sandbox runner code must never reference credential
handling assemblies (add that rule when `Barc.Runner` exists).

## Documentation updates

- `docs/development/project-structure.md` (dependency rules), `docs/development/coding-conventions.md`.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-022](BARC-022.md) — State store port and SQLite implementation with schema migrations
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
