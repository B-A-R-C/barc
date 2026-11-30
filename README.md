# BARC — Broad Autonomous Repository Care

BARC is an open-source system for **autonomous, AI-assisted repository maintenance with bounded authority**. It
analyzes repositories, finds evidence-backed improvement opportunities, turns them into bounded tasks, implements
the ones it is authorized to in an isolated sandbox, proves them with deterministic validation and proposes them as
draft pull requests for human review.

Autonomy never means authority: BARC operates inside explicit security, authorization, quality and budget limits,
never merges its own changes, and records why it did what it did.

> [!IMPORTANT]
> **Project status: bootstrap (`0.1.0-alpha.0`).** Today BARC validates repository configuration and contains the
> domain model, architecture and plan. It does **not** yet analyze repositories, call AI providers, execute code or
> open pull requests. See [IMPLEMENTATION_STATUS.md](IMPLEMENTATION_STATUS.md) and the [roadmap](docs/roadmap/roadmap.md).

## What works today

```bash
git clone https://github.com/B-A-R-C/barc.git && cd barc
dotnet build
dotnet run --project src/Barc.Cli -- --help
dotnet run --project src/Barc.Cli -- version
dotnet run --project src/Barc.Cli -- config validate --path examples/dotnet-library/.barc/config.yaml
```

`barc config validate` checks a `.barc/config.yaml` with hostile-input defenses (no YAML aliases, tags or duplicate
keys; credential-like values rejected; unknown keys are errors) and reports stable diagnostic codes with line and
column. Requires the .NET SDK 11.0.100 or later ([getting started](docs/development/getting-started.md)).

## How BARC is designed to work

```mermaid
flowchart LR
  A[Analyze<br/>deterministic + AI] --> B[Findings<br/>evidence, fingerprints]
  B --> C[Evaluate, risk,<br/>prioritize under budget]
  C --> D[Plan]
  D --> E{Authorize<br/>human or explicit policy}
  E --> F[Execute in sandbox<br/>no secrets, no network]
  F --> G[Validate<br/>build, tests, checks]
  G --> H[Draft pull request]
  H --> I[Human review & merge]
```

Key properties ([architecture overview](docs/architecture/overview.md)):

- **Trusted controller, untrusted sandbox.** Credentials and policy live in the controller; repository code and
  AI-driven tool calls run in an unprivileged sandbox ([ADR-0002](docs/decisions/0002-modular-monolith-with-isolated-runner.md)).
- **Repository configuration can only narrow** operator policy ([ADR-0006](docs/decisions/0006-central-policy-precedence.md)).
- **Discovery is separate from authorization**; agents never authorize or accept their own work
  ([ADR-0010](docs/decisions/0010-task-lifecycle-state-machine.md)).
- **Fail-closed budgets** with reservations before every provider call ([ADR-0011](docs/decisions/0011-fail-closed-budget-enforcement.md)).
- **Provider-independent**: Anthropic and OpenAI first, behind a capability model ([ADR-0007](docs/decisions/0007-provider-integration-taxonomy.md)).
- **GitHub first, not GitHub only** ([GitHub integration](docs/integrations/github.md)).
- **No automatic merging** ([ADR-0012](docs/decisions/0012-no-automatic-merge.md)).

## Documentation

| Topic | Start here |
|---|---|
| Vision, goals, non-goals, use cases | [docs/product/vision.md](docs/product/vision.md) |
| Architecture | [docs/architecture/overview.md](docs/architecture/overview.md) |
| Security model | [docs/security/threat-model.md](docs/security/threat-model.md) · [SECURITY.md](SECURITY.md) |
| Configuration reference | [docs/operations/configuration-reference.md](docs/operations/configuration-reference.md) |
| CLI reference | [docs/reference/cli.md](docs/reference/cli.md) |
| Roadmap and tasks | [docs/roadmap/roadmap.md](docs/roadmap/roadmap.md) |
| Decisions (ADRs) | [docs/decisions/README.md](docs/decisions/README.md) |
| Contributing | [CONTRIBUTING.md](CONTRIBUTING.md) |
| Full index | [docs/README.md](docs/README.md) |

## Related projects

BARC can optionally integrate with **HAIRS — Human <> AI Review System** for independent review; the projects are
independent and neither requires the other ([review systems](docs/integrations/review-systems.md)).

## License

[Apache License 2.0](LICENSE).
