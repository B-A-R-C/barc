# System architecture overview

> **Status:** Target architecture. Implemented in 0.1: the domain skeleton (`Barc.Core`), configuration
> validation (`Barc.Configuration`) and the CLI host (`Barc.Cli`). Every other component on this page is
> planned; the task that introduces it is linked.

BARC is a **modular monolith controller** that drives an **unprivileged sandbox runner**
([ADR-0002](../decisions/0002-modular-monolith-with-isolated-runner.md)). The controller owns policy, credentials,
state and every decision; the runner executes untrusted work (builds, tests, agent tool calls) and owns nothing.

## 1. System context

```mermaid
flowchart TB
  maint([Maintainers / reviewers])
  op([Operator: central policy, credentials, budgets])
  subgraph host["Execution host (CI job or workstation)"]
    barc["barc controller<br/>(trusted)"]
    runner["barc-runner in sandbox<br/>(untrusted, no secrets)"]
    store[(State store<br/>SQLite)]
  end
  scm[(Source control platform<br/>GitHub first)]
  ai[(AI providers<br/>Anthropic, OpenAI, …)]
  review[(Review systems<br/>GitHub reviews, HAIRS, webhook)]

  op -- central policy, price table, secrets --> barc
  barc <--> store
  barc -- "commands / files" --> runner
  runner -- "results / diffs (validated)" --> barc
  barc -- "metered requests" --> ai
  barc -- "read repo, publish draft PRs, checks" --> scm
  barc -- "review requests" --> review
  maint -- "approve plans, review/merge PRs" --> scm
  scm -- "events, outcomes" --> barc
```

## 2. Components and responsibilities

| Component | Namespace / assembly | Responsibility | Status |
|---|---|---|---|
| Domain model | `Barc.Core.Domain`, `.Tasks`, `.Findings`, `.Budget`, `.Providers` | Tasks and lifecycle, findings, risk, money, provider taxonomy; ports | Skeleton implemented (0.1) |
| Configuration | `Barc.Configuration` | Load and validate `.barc/config.yaml`; central policy; effective policy | Repository config implemented; policy planned ([BARC-013](../roadmap/tasks/BARC-013.md), [BARC-014](../roadmap/tasks/BARC-014.md)) |
| CLI host | `Barc.Cli` | Command tree, composition root, output contract | `version`, `config validate` implemented |
| State store | `Barc.Core` port, `Barc.Persistence.Sqlite` | Findings, tasks, transitions, ledger, journals, audit log | Planned ([BARC-022](../roadmap/tasks/BARC-022.md)) |
| Workspace & analysis | `Barc.Core.Analysis` | Read-only snapshot, inventory, deterministic analyzers, SARIF | Planned (M3) |
| Budget | `Barc.Core.Budget` | Price tables, ledger with reservations, scopes, governor | Types only; ledger planned (M4) |
| Provider gateway | `Barc.Core.Providers`, `Barc.Providers.*` | Capability model, metered gateway, adapters | Taxonomy only; planned (M5) |
| Discovery & planning | `Barc.Core.Discovery`, `.Planning` | Intake, dedup, scoring, risk, prioritization, plans, authorization | Planned (M6) |
| Execution | `Barc.Core.Execution`, `Barc.Runner` | Tool loop, sandbox protocol, change-set policy, validation | Planned (M7) |
| Platform integration | `Barc.Core.Platform`, `Barc.Integrations.GitHub` | Branches, commits, PRs, checks, events, reconciliation | Planned (M8) |
| Orchestration | `Barc.Core.Orchestration` | End-to-end runs, triggers, locks, scheduling | Planned (M9) |
| Review gateway | `Barc.Core.Review` | Review requests and decisions, independence rules | Planned (M10) |

## 3. Dependency rules

```mermaid
flowchart LR
  Cli[Barc.Cli] --> Config[Barc.Configuration]
  Cli --> Core[Barc.Core]
  Config --> Core
  Cli -.planned.-> Sqlite[Barc.Persistence.Sqlite]
  Cli -.planned.-> Prov[Barc.Providers.*]
  Cli -.planned.-> GH[Barc.Integrations.GitHub]
  Sqlite -.-> Core
  Prov -.-> Core
  GH -.-> Core
  Runner[Barc.Runner<br/>separate executable] -.-> Core
```

- `Barc.Core` references no packages and no other BARC assembly. Adapters depend on `Barc.Core`, never the
  reverse (dependency inversion).
- Only `Barc.Cli` (the composition root) references adapters.
- `Barc.Runner` shares only protocol contracts with the controller; it never references configuration,
  persistence, providers or platform adapters, so it cannot accidentally load credentials.

## 4. Primary data flow: a proactive maintenance run

```mermaid
sequenceDiagram
  autonumber
  participant T as Trigger
  participant C as Controller
  participant S as State store
  participant R as Sandbox runner
  participant P as AI provider (via metered gateway)
  participant G as Platform (GitHub)
  participant H as Human

  T->>C: run requested (schedule / manual / event)
  C->>C: snapshot = commit SHA + config hash; effective policy
  C->>S: begin run (idempotency key), journal step
  C->>R: deterministic analyzers on read-only snapshot
  R-->>C: raw results (untrusted)
  C->>P: optional AI discovery (bounded, budget reserved)
  P-->>C: structured findings (validated)
  C->>C: intake: verify evidence, fingerprint, dedup, suppress
  C->>C: evaluate, classify risk, prioritize under budget, plan
  alt policy may authorize (risk ≤ auto_authorize_max, never high/critical)
    C->>S: Authorized by Policy
  else human authorization required
    C->>G: (optional) issue / comment requesting approval
    H->>G: approves plan
    G-->>C: approval event → Authorized by Human
  end
  C->>R: execute plan via tool loop (tools run in sandbox)
  R-->>C: change set
  C->>C: policy check on actual diff, secret scan
  C->>R: run required validation commands
  R-->>C: machine-readable results
  C->>G: publish draft PR (privileged publish step)
  H->>G: review, merge or close
  G-->>C: outcome → Completed / Rejected (fingerprint remembered)
```

Reactive runs (CI failure, advisory, labeled issue) enter the same pipeline at *analysis* with a narrowed scope
([BARC-095](../roadmap/tasks/BARC-095.md), [BARC-096](../roadmap/tasks/BARC-096.md)).

## 5. Deployment modes

| Mode | Description | Status |
|---|---|---|
| Local CLI | Developer runs `barc` in a clone; reports only, or patches written to disk | `config validate` today; analysis from M3 |
| GitHub Actions | Scheduled/manual/event workflows; unprivileged analysis job + privileged publish job ([ADR-0013](../decisions/0013-github-authentication-and-privilege-split.md)) | Planned ([BARC-087](../roadmap/tasks/BARC-087.md)) |
| Self-hosted runner | Same workflow on infrastructure with a durable state volume and container runtime | Planned (documentation in M11) |

A long-running service (webhook receiver, multi-repository scheduler) is deliberately **not** planned before 1.0.

## 6. Cross-cutting concerns

| Concern | Document |
|---|---|
| Configuration and policy layering | [configuration.md](configuration.md) |
| Task lifecycle | [task-lifecycle.md](task-lifecycle.md) |
| Discovery, deduplication, prioritization, loop prevention | [discovery-and-planning.md](discovery-and-planning.md) |
| Agent lifecycle, tool loop and sandbox | [agent-execution.md](agent-execution.md) |
| AI providers | [ai-providers.md](ai-providers.md) |
| Budgets | [budget.md](budget.md) |
| Validation | [validation.md](validation.md) |
| Persistence, idempotency, error handling and recovery | [persistence-and-recovery.md](persistence-and-recovery.md) |
| Observability and reporting | [observability.md](observability.md) |
| Extensibility | [extensibility.md](extensibility.md) |
| Trust boundaries and threats | [../security/threat-model.md](../security/threat-model.md) |
| GitHub | [../integrations/github.md](../integrations/github.md) |
| Review systems and HAIRS | [../integrations/review-systems.md](../integrations/review-systems.md) |

## 7. Architectural risks

| Risk | Impact | Mitigation |
|---|---|---|
| BARC-owned tool loop is less capable than vendor coding agents | Lower-quality proposals | Start with narrow, well-validated task types; evaluate CLI adapters in the sandbox later ([BARC-108](../roadmap/tasks/BARC-108.md)) |
| Sandbox escape or misconfiguration on CI runners | Credential theft | Credentials never enter the sandbox at all; privileged publish job never runs repo code; external review ([BARC-109](../roadmap/tasks/BARC-109.md)) |
| Prompt injection steering the agent | Harmful or useless changes | Policy enforced outside the model; diff-based path checks; validation; human review; injection corpus ([BARC-103](../roadmap/tasks/BARC-103.md)) |
| State loss in ephemeral CI | Duplicate work, budget uncertainty | Reconcilable metadata; fail-closed ledger; durable storage recommendation ([ADR-0014](../decisions/0014-persistence-strategy.md)) |
| Low-value churn | Maintainer fatigue, distrust | Value thresholds, cooldowns, churn guard, `max_open`, outcome metrics ([BARC-068](../roadmap/tasks/BARC-068.md), [BARC-097](../roadmap/tasks/BARC-097.md)) |
| Provider API drift | Broken adapters | Capability data, conformance suite ([BARC-059](../roadmap/tasks/BARC-059.md)), adapters isolated in their own assemblies |
