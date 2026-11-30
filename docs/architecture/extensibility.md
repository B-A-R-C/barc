# Extensibility model

> **Status:** Implemented in 0.1: extensible *data* only — finding categories are validated strings rather than
> a closed enum, and configuration keys are versioned via `schema_version`. · Planned: the extension contracts
> listed below, introduced by the tasks that need them. No extension loading mechanism exists.

## Extension points

| Extension point | Port (planned) | First implementations | Task | Stability before 1.0 |
|---|---|---|---|---|
| AI providers | `IModelClient` + capability metadata | Fake, Anthropic, OpenAI | [BARC-049](../roadmap/tasks/BARC-049.md) | Evolving |
| Analyzers | `IAnalyzer` producing findings | Markers, duplication, manifests, docs, SARIF import | [BARC-034](../roadmap/tasks/BARC-034.md) | Evolving |
| Source control platforms | `ISourceControlPlatform` (repositories, branches, proposals, checks, issues) | GitHub | [BARC-081](../roadmap/tasks/BARC-081.md) | Evolving |
| Review systems | `IReviewGateway` | GitHub reviews, webhook, HAIRS | [BARC-098](../roadmap/tasks/BARC-098.md) | Evolving |
| Sandbox backends | Runner backend behind the controller–runner protocol | Rootless container | [BARC-070](../roadmap/tasks/BARC-070.md), [BARC-071](../roadmap/tasks/BARC-071.md) | Evolving |
| State store | `IStateStore` | SQLite | [BARC-022](../roadmap/tasks/BARC-022.md) | Internal |
| Validation steps | Configuration (`commands`) | Any argv command | — | Configuration schema v1 |
| Report consumers | Versioned JSON reports | Markdown renderer | [BARC-027](../roadmap/tasks/BARC-027.md) | Versioned format |

Integrations that only need to *consume* BARC (dashboards, bots) should use the versioned JSON outputs and
reports, not internal types.

## How an extension plugs in

```mermaid
flowchart LR
  subgraph Core["Barc.Core (no packages)"]
    P1[IModelClient]
    P2[IAnalyzer]
    P3[ISourceControlPlatform]
    P4[IReviewGateway]
  end
  A1[Barc.Providers.Anthropic] --> P1
  A2[Barc.Integrations.GitHub] --> P3
  A3[built-in analyzers<br/>Barc.Core.Discovery] --> P2
  CLI[Barc.Cli composition root] --> A1 & A2 & A3
  CLI -. selects by central policy .-> Core
```

1. Implement the port in its own assembly when it brings a dependency or a trust concern (ADR-0003); otherwise
   in a `Barc.Core` namespace.
2. Declare capabilities and identifiers as data (provider id, analyzer id and version, platform id).
3. Register it in the composition root ([BARC-030](../roadmap/tasks/BARC-030.md)).
4. Pass the port's **contract test suite**: every port ships reusable tests that any implementation must pass
   (e.g. provider conformance [BARC-059](../roadmap/tasks/BARC-059.md); the fake provider passes the same suite).
5. Enable it through central policy; repository configuration can only select among what is enabled.

A guide for contributors is in [development/extension-development.md](../development/extension-development.md).

## Versioning of contracts

- Each port's data contracts carry an explicit version where they cross a process or persistence boundary
  (runner protocol, reports, review requests, state store schema).
- In-process interfaces are **not** a stable public API before 1.0; they may change in minor releases with
  release notes.
- At 1.0 ([BARC-111](../roadmap/tasks/BARC-111.md)) the configuration schema, CLI, report formats and the
  review/webhook contract are frozen under semantic versioning; in-process ports are frozen only if a supported
  out-of-tree extension model has been adopted by then.
- Analyzer ids and versions are part of the finding fingerprint input, so changing an analyzer's identity is a
  breaking change for deduplication and must be versioned deliberately.

## Recommendation: compile-time registration, no plugin loading before 1.0

BARC will **not** load third-party assemblies at runtime before 1.0. Extensions are contributed to the repository
(or built into a custom distribution) and registered at compile time.

Reasons:

- **Trust boundary.** The controller holds provider credentials and platform write tokens. A runtime-loaded
  plugin runs with all of them; it would need the same review as core code anyway.
- **Supply chain.** Dynamic loading bypasses lock files, package source mapping and SBOM generation (ADR-0004).
- **Contract maturity.** The ports are still evolving; freezing a binary plugin API now would lock in mistakes.
- **Native AOT and trimming** (possible future distribution choices) are incompatible with reflection-based
  discovery.

Alternatives for out-of-tree extension that preserve the trust model and are preferred over in-process plugins:

- **Analyzers:** run any external tool as a validation/analysis command in the sandbox and import its SARIF
  output ([BARC-039](../roadmap/tasks/BARC-039.md)). This covers most analyzer needs with no code in the controller.
- **Review systems:** the signed webhook adapter ([BARC-100](../roadmap/tasks/BARC-100.md)).
- **Providers:** OpenAI-compatible or enterprise endpoints via a configurable adapter, if and when its
  capability metadata can be declared safely.

Revisiting this (e.g. out-of-process plugins over a versioned protocol) requires an ADR after 1.0.
