# Project structure

> **Status:** The tree below reflects the repository at 0.1.0-alpha. Planned assemblies are listed separately
> and do not exist yet.

## Repository layout

```text
barc/
├── .barc/config.yaml              BARC's own configuration (dogfooding; validated in CI)
├── .github/
│   ├── workflows/ci.yml           Build, format check and tests on Linux, Windows, macOS
│   └── dependabot.yml             Updates for pinned actions and NuGet packages
├── docs/                          Product, architecture, security, development, operations, governance
│   ├── decisions/                 Architecture Decision Records
│   └── roadmap/                   Roadmap, task files (tasks/BARC-NNN.md) and tasks.json index
├── examples/                      Realistic configurations, validated by tests
├── schemas/
│   └── barc-config.v1.schema.json JSON Schema for editor support (validator is authoritative)
├── src/
│   ├── Barc.Core/                 Domain model and (future) ports — no package references
│   │   ├── Budget/                Money, CostKind
│   │   ├── Domain/                RiskLevel, ConfidenceLevel, ComplexityLevel, Actor
│   │   ├── Findings/              Finding, Evidence, FindingCategory, FindingFingerprint
│   │   ├── Providers/             ProviderKind, BillingModel, ModelTier, ReasoningEffort, AgentActivity
│   │   ├── Tasks/                 TaskState, TaskLifecycle, EngineeringTask, TaskTransition, TaskId
│   │   └── Text/                  KebabCase
│   ├── Barc.Configuration/        Loading and validating .barc/config.yaml
│   │   ├── Diagnostics/           ConfigurationDiagnostic, DiagnosticCodes, DiagnosticBag
│   │   ├── Model/                 Immutable validated configuration (BarcConfiguration)
│   │   ├── Validation/            ConfigurationValidator, DurationParser, PathPatterns
│   │   ├── Yaml/                  YamlSecurityScanner, SecretPatterns, RawConfiguration DTOs
│   │   └── ConfigurationLoader.cs Public entry point
│   └── Barc.Cli/                  `barc` executable
│       ├── Commands/              VersionCommand, ConfigCommand
│       ├── BarcCli.cs             Command tree, logging setup, parse-error handling
│       └── ExitCodes.cs           Exit code contract
├── tests/
│   ├── Barc.Core.Tests/
│   ├── Barc.Configuration.Tests/  Includes example ↔ JSON Schema conformance tests
│   └── Barc.Cli.Tests/            Runs the real command tree in-process
├── Barc.slnx                      Solution (XML solution format)
├── Directory.Build.props          Shared build settings and version
├── Directory.Packages.props       Central package versions (with justification per package)
├── global.json                    SDK pin and test runner selection
├── nuget.config                   nuget.org only, with package source mapping
└── README.md, CONTRIBUTING.md, SECURITY.md, CHANGELOG.md, IMPLEMENTATION_STATUS.md, LICENSE
```

## Assemblies and dependency rules

Assemblies are split only for dependency or trust reasons
([ADR-0003](../decisions/0003-dotnet-platform-and-assembly-layout.md)). Dependencies point inward toward
`Barc.Core`.

```mermaid
flowchart TB
  subgraph Existing
    CLI[Barc.Cli<br/>System.CommandLine, M.E.Logging]
    CFG[Barc.Configuration<br/>YamlDotNet]
    CORE[Barc.Core<br/>BCL only]
  end
  subgraph Planned["Planned (not yet created)"]
    SQL[Barc.Persistence.Sqlite<br/>BARC-022]
    PA[Barc.Providers.Anthropic<br/>BARC-054]
    PO[Barc.Providers.OpenAI<br/>BARC-055]
    GH[Barc.Integrations.GitHub<br/>BARC-081/082]
    RUN[Barc.Runner executable<br/>BARC-070]
  end
  CLI --> CFG --> CORE
  CLI --> CORE
  CLI -.-> SQL & PA & PO & GH
  SQL -.-> CORE
  PA -.-> CORE
  PO -.-> CORE
  GH -.-> CORE
  RUN -.-> CORE
```

Rules:

1. `Barc.Core` references no NuGet packages and no other BARC assembly.
2. Adapter assemblies (persistence, providers, integrations) reference `Barc.Core` only — never each other and
   never `Barc.Cli`.
3. `Barc.Cli` is the composition root; it is the only assembly that knows all implementations.
4. `Barc.Runner` (planned) runs inside the sandbox and must not reference provider, integration or persistence
   assemblies, so credentials and state access cannot be linked into the untrusted side
   ([ADR-0002](../decisions/0002-modular-monolith-with-isolated-runner.md)).
5. Tests may reference the assembly under test and use `InternalsVisibleTo`.

Rules 1–3 are currently upheld by review; architecture tests that enforce them automatically are planned with
[BARC-030](../roadmap/tasks/BARC-030.md).

## Namespaces for future modules

Discovery, planning, budget and validation logic will live in `Barc.Core` namespaces (`Barc.Core.Discovery`,
`Barc.Core.Planning`, `Barc.Core.Budget`, `Barc.Core.Validation`) until a dependency forces an assembly split.
