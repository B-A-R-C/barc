# ADR-0003: .NET 11 platform and a minimal assembly layout

- Status: Accepted
- Date: 2026-11-30

## Context

The project brief asks for modern C#/.NET using the latest stable SDK, cross-platform support with Linux first,
and warns against fragmenting the solution into many assemblies that merely mirror conceptual modules.

At bootstrap time (November 2026) the supported releases are .NET 10 (LTS) and .NET 11 (STS). Both reach end of
support on 2028-11-14, so the LTS release offers no longer support window than the latest release.

## Decision

1. **Platform:** target `net11.0`, pin SDK `11.0.100` with `rollForward: latestFeature` in `global.json`.
   Plan to move to .NET 12 (LTS, expected November 2027) during M11/M12 so that 1.0 ships on an LTS release.
2. **Naming:** namespaces and assemblies use `Barc.*` (the .NET guideline for acronyms longer than two
   letters). The product name remains "BARC"; the executable is `barc`.
3. **Assemblies:** start with three production assemblies and add new ones only when a boundary is
   justified by *dependencies* or *trust*, not by concept:

| Assembly | Responsibility | May reference |
|---|---|---|
| `Barc.Core` | Domain model (tasks, findings, risk, money), ports (interfaces) | BCL only — no packages |
| `Barc.Configuration` | Loading and validating repository configuration and central policy | Core, YamlDotNet |
| `Barc.Cli` | `barc` executable, command tree, composition root | everything |

Planned assemblies, each created by the task that first needs it:

| Planned assembly | Justification | Task |
|---|---|---|
| `Barc.Persistence.Sqlite` | Isolates the SQLite dependency behind the state store port | BARC-022 |
| `Barc.Providers.Anthropic`, `Barc.Providers.OpenAI` | Isolate vendor HTTP contracts; optional at deployment | BARC-054, BARC-055 |
| `Barc.Runner` | Separate executable for the sandbox trust boundary (ADR-0002) | BARC-070 |
| `Barc.Integrations.GitHub` | Isolates platform API contracts and credentials | BARC-081, BARC-082 |

Discovery, planning, budget and validation logic live in `Barc.Core` namespaces (`Barc.Core.Discovery`, …) until
a dependency forces a split. Architecture tests (planned with BARC-030) enforce that `Barc.Core` references no
packages and that dependencies point inward.

## Consequences

- Few projects, fast builds, simple navigation; module boundaries are still explicit through namespaces.
- STS platform for pre-1.0 releases; a planned platform upgrade before 1.0.

## Alternatives considered

- **.NET 10 LTS:** equal support horizon, older language and runtime; rejected because the brief asks for the
  latest stable SDK and LTS gives no support advantage here.
- **One assembly per conceptual module** (`BARC.Discovery`, `BARC.Planning`, `BARC.Budget`, …): adds build and
  versioning overhead before any of these modules has its own dependencies.
