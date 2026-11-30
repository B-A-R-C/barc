# Roadmap

> **Status:** Plan. Only M0 work is (partly) complete; every other milestone is planned. Progress is tracked in
> the task files' `status` field, mirrored in [`tasks.json`](tasks.json) and summarized in
> [IMPLEMENTATION_STATUS.md](../../IMPLEMENTATION_STATUS.md). This file's task tables are generated from the
> canonical task list; repository tests verify that task files, `tasks.json` and these tables agree.

## How to read this roadmap

- **Milestones** are demonstrable capabilities, ordered by dependency and risk. The order deviates from the
  initial suggestion in two deliberate ways: **budget enforcement (M4) precedes provider integration (M5)** so that
  no real provider call can ever exist without fail-closed metering, and **persistence and audit (M2)** precede
  every component that makes decisions.
- **Tasks** (`BARC-NNN`) are small enough for one focused development session. Each task file lists blocking and
  optional dependencies, acceptance criteria, tests, security considerations and documentation updates.
- **Priorities:** `critical` (on the path to MVP or a security invariant), `high`, `medium`, `low`.
- **Complexity:** `small` (≤ 1 day), `medium` (1–3 days), `large` (3–5 days; consider splitting further).

## Release plan

| Release | Milestones | Demonstrable outcome |
|---|---|---|
| 0.1.0-alpha | M0 | Configuration validation; architecture and plan |
| 0.2.0 | M1, M2 | Enforceable policy; durable, auditable state |
| 0.3.0 | M3, M4 | Deterministic findings reports; budget enforcement |
| 0.4.0 | M5, M6 | AI-assisted discovery and plans (no code changes) |
| **0.5.0 — MVP** | M7, M8 | **Sandboxed execution and validated draft pull requests on GitHub** |
| 0.6.0 | M9 | Continuous, reactive, budget-aware operation |
| 0.7.0 | M10 | Independent review integrations |
| 0.9.0 | M11 | Release candidate after hardening and external review |
| 1.0.0 | M12 | Stable release with frozen public contracts |

**MVP scope** (0.5.0): one repository at a time; GitHub; Anthropic and OpenAI direct APIs; container sandbox on
Linux; draft PRs only; no automatic merge; human or low-risk policy authorization.

**Stable release scope** (1.0.0): MVP plus autonomous scheduling, reactive workflows, review integrations,
hardened supply chain, frozen configuration/CLI/report contracts and documented operations.

## Dependency overview

```mermaid
flowchart LR
  M0[M0 Foundation] --> M1[M1 Config & Policy]
  M0 --> M2[M2 Persistence & Audit]
  M1 --> M3[M3 Analysis]
  M2 --> M3
  M1 --> M4[M4 Budget]
  M2 --> M4
  M4 --> M5[M5 Providers]
  M3 --> M6[M6 Discovery & Planning]
  M5 --> M6
  M6 --> M7[M7 Execution & Validation]
  M7 --> M8[M8 GitHub — MVP]
  M8 --> M9[M9 Autonomous Operation]
  M8 --> M10[M10 Review]
  M5 --> M10
  M9 --> M11[M11 Hardening]
  M10 --> M11
  M11 --> M12[M12 1.0]
```

## Critical path

Longest chain of blocking dependencies weighted by complexity (small = 1, medium = 2, large = 3):

**To 1.0:** [BARC-001](tasks/BARC-001.md) → [BARC-002](tasks/BARC-002.md) → [BARC-003](tasks/BARC-003.md) → [BARC-004](tasks/BARC-004.md) → [BARC-011](tasks/BARC-011.md) → [BARC-020](tasks/BARC-020.md) → [BARC-022](tasks/BARC-022.md) → [BARC-043](tasks/BARC-043.md) → [BARC-044](tasks/BARC-044.md) → [BARC-065](tasks/BARC-065.md) → [BARC-066](tasks/BARC-066.md) → [BARC-067](tasks/BARC-067.md) → [BARC-080](tasks/BARC-080.md) → [BARC-087](tasks/BARC-087.md) → [BARC-105](tasks/BARC-105.md) → [BARC-109](tasks/BARC-109.md) → [BARC-111](tasks/BARC-111.md) → [BARC-112](tasks/BARC-112.md) → [BARC-114](tasks/BARC-114.md)

**To MVP (end of M8):** [BARC-001](tasks/BARC-001.md) → [BARC-002](tasks/BARC-002.md) → [BARC-003](tasks/BARC-003.md) → [BARC-004](tasks/BARC-004.md) → [BARC-011](tasks/BARC-011.md) → [BARC-020](tasks/BARC-020.md) → [BARC-022](tasks/BARC-022.md) → [BARC-043](tasks/BARC-043.md) → [BARC-044](tasks/BARC-044.md) → [BARC-065](tasks/BARC-065.md) → [BARC-066](tasks/BARC-066.md) → [BARC-067](tasks/BARC-067.md) → [BARC-080](tasks/BARC-080.md) → [BARC-087](tasks/BARC-087.md) → [BARC-088](tasks/BARC-088.md)

Tasks on these chains should be staffed first; slippage on them delays the corresponding release. Parallel work
(analyzers, reporting, CLI conveniences) should not displace them.

<a id="m0"></a>

## M0 — Project Foundation

| | |
|---|---|
| **Objective** | Establish a compilable, tested, documented foundation with explicit architecture decisions and a dependency-aware plan. |
| **Scope** | Repository skeleton, governance documents, .NET solution with quality gates, domain skeleton (task lifecycle, findings), repository configuration schema v1 with validation, minimal CLI, CI, architecture documentation, ADRs, roadmap and task index. |
| **Deliverables** | `barc --help`, `barc version`, `barc config validate`; schema `barc-config.v1`; examples; ADR-0001…0016; 114 task definitions; consistency tests. |
| **Prerequisites** | None. |
| **Target release** | 0.1.0-alpha |
| **Estimated complexity** | Medium (10 tasks) |
| **Key risks** | Over-specifying future design before implementation feedback (mitigated: ADR-0014 left Proposed; tasks reference decisions rather than duplicating them). |
| **Verification strategy** | Automated: build, tests, format, repository consistency tests. Manual: maintainer review of ADRs and roadmap. |

**Milestone dependencies:** none.

**Acceptance criteria:**

- [x] `dotnet build -c Release` with zero warnings and `dotnet test --solution Barc.slnx` green on Linux (verified locally) and on the CI matrix (Linux, Windows, macOS: 205/205 on the first GitHub run).
- [x] `barc config validate` accepts every example and rejects the hostile-input corpus with stable diagnostic codes.
- [x] Task index is consistent with task files; the dependency graph is acyclic and every link in the documentation resolves (repository tests).
- [x] Documentation distinguishes implemented and planned behavior on every page.

**Definition of Done:** all acceptance criteria verified; every task in the milestone `done`; documentation and `IMPLEMENTATION_STATUS.md` updated; release notes written.

| Task | Title | Priority | Status | Blocked by | Complexity | Risk |
|---|---|---|---|---|---|---|
| [BARC-001](tasks/BARC-001.md) ⚑ | Repository skeleton, licensing and governance documents | high | done | — | small | low |
| [BARC-002](tasks/BARC-002.md) ⚑ | .NET solution, shared build settings, analyzers and central package management | high | done | [BARC-001](tasks/BARC-001.md) | small | low |
| [BARC-003](tasks/BARC-003.md) ⚑ | Core domain skeleton: task lifecycle state machine and finding model | high | done | [BARC-002](tasks/BARC-002.md) | medium | low |
| [BARC-004](tasks/BARC-004.md) ⚑ | Repository configuration schema v1, loader and validator | high | done | [BARC-002](tasks/BARC-002.md), [BARC-003](tasks/BARC-003.md) | medium | medium |
| [BARC-005](tasks/BARC-005.md) | CLI skeleton: help, version and config validate | high | done | [BARC-004](tasks/BARC-004.md) | small | low |
| [BARC-006](tasks/BARC-006.md) | Continuous integration workflow | high | done | [BARC-002](tasks/BARC-002.md) | small | low |
| [BARC-007](tasks/BARC-007.md) | Architecture documentation, ADRs, roadmap and task index | high | done | [BARC-001](tasks/BARC-001.md) | large | low |
| [BARC-008](tasks/BARC-008.md) | Repository consistency tests: task index, dependency graph and documentation links | medium | done | [BARC-007](tasks/BARC-007.md) | small | low |
| [BARC-009](tasks/BARC-009.md) | Configure repository protections: branch protection, required checks, CODEOWNERS, private vulnerability reporting | high | planned | [BARC-006](tasks/BARC-006.md) | small | low |
| [BARC-010](tasks/BARC-010.md) | Adopt a code of conduct and designate an enforcement contact | medium | planned | [BARC-001](tasks/BARC-001.md) | small | low |

<a id="m1"></a>

## M1 — Configuration, Policy and CLI

| | |
|---|---|
| **Objective** | Make policy enforceable: precise path semantics, central operator policy, effective policy with provenance, and task definition files. |
| **Scope** | Glob matcher, central policy file, restrictive merge, `config explain`, schema evolution, `config init`, CLI JSON envelope, fuzzing corpus. |
| **Deliverables** | `Barc.Configuration` policy model; `barc config explain|init|migrate`; `schemas/barc-policy.v1.schema.json`; `schemas/barc-task.v1.schema.json`. |
| **Prerequisites** | M0. |
| **Target release** | 0.2.0 |
| **Estimated complexity** | Medium (9 tasks) |
| **Key risks** | Glob semantics differing across platforms (case sensitivity); policy merge rules that are surprising to operators. |
| **Verification strategy** | Table-driven unit tests, conformance tests on the CI matrix, fuzzing job. |

**Milestone dependencies:** [M0](#m0).

**Acceptance criteria:**

- [ ] For every key, effective value = most restrictive of built-in, central and repository layers, proven by table-driven tests.
- [ ] `barc config explain` shows each effective value with the layer that determined it.
- [ ] Path matcher passes a published conformance table on Linux, Windows and macOS.
- [ ] Configuration parsing survives a fuzzing run of at least 1 hour without crashes or hangs (documented seed corpus).

**Definition of Done:** all acceptance criteria verified; every task in the milestone `done`; documentation and `IMPLEMENTATION_STATUS.md` updated; release notes written.

| Task | Title | Priority | Status | Blocked by | Complexity | Risk |
|---|---|---|---|---|---|---|
| [BARC-011](tasks/BARC-011.md) ⚑ | Glob path matcher with specified, tested semantics | critical | planned | [BARC-004](tasks/BARC-004.md) | medium | medium |
| [BARC-012](tasks/BARC-012.md) | Explicit task definition files (.barc/tasks/*.yaml): schema and validation | high | planned | [BARC-004](tasks/BARC-004.md), [BARC-011](tasks/BARC-011.md) | medium | low |
| [BARC-013](tasks/BARC-013.md) | Central operator policy file: model, loading and validation | critical | planned | [BARC-004](tasks/BARC-004.md) | medium | medium |
| [BARC-014](tasks/BARC-014.md) | Effective policy computation: restrictive merge of central policy and repository configuration | critical | planned | [BARC-011](tasks/BARC-011.md), [BARC-013](tasks/BARC-013.md) | medium | high |
| [BARC-015](tasks/BARC-015.md) | barc config explain: effective policy with provenance | medium | planned | [BARC-014](tasks/BARC-014.md) | small | low |
| [BARC-016](tasks/BARC-016.md) | Configuration schema evolution: version negotiation and migration framework | medium | planned | [BARC-004](tasks/BARC-004.md) | medium | medium |
| [BARC-017](tasks/BARC-017.md) | barc config init: commented starter configuration | low | planned | [BARC-004](tasks/BARC-004.md) | small | low |
| [BARC-018](tasks/BARC-018.md) | CLI output contract: JSON envelope, exit codes and terminal handling | medium | planned | [BARC-005](tasks/BARC-005.md) | small | low |
| [BARC-019](tasks/BARC-019.md) | Hostile-input corpus and fuzzing harness for configuration parsing | medium | planned | [BARC-004](tasks/BARC-004.md) | medium | low |

<a id="m2"></a>

## M2 — Domain Core, Persistence and Audit

| | |
|---|---|
| **Objective** | Make state durable, auditable and recoverable. |
| **Scope** | Fingerprint v1, complete task aggregate, SQLite state store with migrations, hash-chained audit log, run identity and idempotency, step journal, snapshot identity, run reports, telemetry conventions, `barc state`, DI composition root. |
| **Deliverables** | `Barc.Persistence.Sqlite`; `schemas/barc-run-report.v1.schema.json`; `barc state` commands. |
| **Prerequisites** | M0; M1 for policy hashing in run identity (BARC-014 optional). |
| **Target release** | 0.2.0 |
| **Estimated complexity** | Large (11 tasks) |
| **Key risks** | Schema churn in early persistence; SQLite file placement in CI (ADR-0014 open question). |
| **Verification strategy** | Fault-injection tests, golden fingerprint corpus, migration tests from every released schema. |

**Milestone dependencies:** [M0](#m0), [M1](#m1).

**Acceptance criteria:**

- [ ] Killing the process at any journaled step and restarting resumes without duplicate side effects (fault-injection tests).
- [ ] Audit log tampering (edit, delete, reorder) is detected by verification.
- [ ] Fingerprints are stable under unrelated edits and line shifts (golden tests).

**Definition of Done:** all acceptance criteria verified; every task in the milestone `done`; documentation and `IMPLEMENTATION_STATUS.md` updated; release notes written.

| Task | Title | Priority | Status | Blocked by | Complexity | Risk |
|---|---|---|---|---|---|---|
| [BARC-020](tasks/BARC-020.md) ⚑ | Finding fingerprint algorithm v1 | critical | planned | [BARC-003](tasks/BARC-003.md), [BARC-011](tasks/BARC-011.md) | medium | medium |
| [BARC-021](tasks/BARC-021.md) | Task aggregate completion: plans, attempts, authorization records and risk changes | critical | planned | [BARC-003](tasks/BARC-003.md) | medium | medium |
| [BARC-022](tasks/BARC-022.md) ⚑ | State store port and SQLite implementation with schema migrations | critical | planned | [BARC-020](tasks/BARC-020.md), [BARC-021](tasks/BARC-021.md) | large | medium |
| [BARC-023](tasks/BARC-023.md) | Append-only, hash-chained audit log | high | planned | [BARC-022](tasks/BARC-022.md) | medium | medium |
| [BARC-024](tasks/BARC-024.md) | Run identity, idempotency keys and duplicate-run detection | high | planned | [BARC-022](tasks/BARC-022.md) | medium | medium |
| [BARC-025](tasks/BARC-025.md) | Step journal for resumable workflows | high | planned | [BARC-022](tasks/BARC-022.md), [BARC-024](tasks/BARC-024.md) | medium | medium |
| [BARC-026](tasks/BARC-026.md) | Repository snapshot identity and staleness detection | high | planned | [BARC-011](tasks/BARC-011.md), [BARC-021](tasks/BARC-021.md) | small | low |
| [BARC-027](tasks/BARC-027.md) | Run report model, JSON schema and Markdown rendering | high | planned | [BARC-021](tasks/BARC-021.md) | medium | low |
| [BARC-028](tasks/BARC-028.md) | Telemetry conventions: activities, metrics, log event ids and redaction | medium | planned | [BARC-005](tasks/BARC-005.md) | medium | low |
| [BARC-029](tasks/BARC-029.md) | barc state: read-only inspection commands | medium | planned | [BARC-022](tasks/BARC-022.md), [BARC-018](tasks/BARC-018.md) | small | low |
| [BARC-030](tasks/BARC-030.md) | Dependency injection composition root | medium | planned | [BARC-022](tasks/BARC-022.md) | small | low |

<a id="m3"></a>

## M3 — Repository Analysis

| | |
|---|---|
| **Objective** | Produce useful, deterministic findings without AI and without executing repository code. |
| **Scope** | Read-only workspace, file inventory, language detection, analyzer contract, built-in analyzers (markers, duplication, dependency inventory, documentation integrity), SARIF import, `barc analyze`. |
| **Deliverables** | `barc analyze` producing a findings report (JSON + Markdown). |
| **Prerequisites** | M1 (path matcher), M2 (fingerprints, snapshot, reports). |
| **Target release** | 0.3.0 |
| **Estimated complexity** | Large (10 tasks) |
| **Key risks** | Noisy analyzers eroding trust; performance on large repositories. |
| **Verification strategy** | Golden-output tests on fixture repositories; determinism test running twice; architecture tests. |

**Milestone dependencies:** [M1](#m1), [M2](#m2).

**Acceptance criteria:**

- [ ] `barc analyze` on BARC's own repository and two public reference repositories completes, is deterministic across runs and platforms, and reads nothing outside analysis scope.
- [ ] SARIF from at least two tools (e.g. CodeQL, Roslyn analyzers) ingests into fingerprinted findings.
- [ ] No analyzer executes repository code (enforced by architecture test).

**Definition of Done:** all acceptance criteria verified; every task in the milestone `done`; documentation and `IMPLEMENTATION_STATUS.md` updated; release notes written.

| Task | Title | Priority | Status | Blocked by | Complexity | Risk |
|---|---|---|---|---|---|---|
| [BARC-031](tasks/BARC-031.md) | Read-only repository workspace: snapshot at commit, path policy and access limits | critical | planned | [BARC-011](tasks/BARC-011.md), [BARC-026](tasks/BARC-026.md) | medium | high |
| [BARC-032](tasks/BARC-032.md) | File inventory: ignore rules, binary and generated file detection, size limits | high | planned | [BARC-031](tasks/BARC-031.md) | medium | low |
| [BARC-033](tasks/BARC-033.md) | Language and build-system detection | medium | planned | [BARC-032](tasks/BARC-032.md) | small | low |
| [BARC-034](tasks/BARC-034.md) | Analyzer extension contract and deterministic analyzer pipeline | critical | planned | [BARC-032](tasks/BARC-032.md), [BARC-020](tasks/BARC-020.md) | medium | medium |
| [BARC-035](tasks/BARC-035.md) | Analyzer: work-item markers (TODO, FIXME, HACK) | low | planned | [BARC-034](tasks/BARC-034.md) | small | low |
| [BARC-036](tasks/BARC-036.md) | Analyzer: language-agnostic duplicate code detection | medium | planned | [BARC-034](tasks/BARC-034.md) | large | low |
| [BARC-037](tasks/BARC-037.md) | Analyzer: offline dependency manifest inventory | medium | planned | [BARC-034](tasks/BARC-034.md), [BARC-033](tasks/BARC-033.md) | medium | low |
| [BARC-038](tasks/BARC-038.md) | Analyzer: documentation integrity | low | planned | [BARC-034](tasks/BARC-034.md) | small | low |
| [BARC-039](tasks/BARC-039.md) | SARIF ingestion of existing tool results as findings | high | planned | [BARC-034](tasks/BARC-034.md) | medium | medium |
| [BARC-040](tasks/BARC-040.md) | barc analyze: local deterministic analysis with findings report | high | planned | [BARC-034](tasks/BARC-034.md), [BARC-027](tasks/BARC-027.md) | medium | low |

<a id="m4"></a>

## M4 — Budget and Cost Accounting

| | |
|---|---|
| **Objective** | Enforce money, token, time and concurrency limits fail-closed before any real provider call exists. |
| **Scope** | Usage/cost model, price table, ledger with reservations, hierarchical scopes, funding sources, execution governor, budget reporting, exhaustion defenses. |
| **Deliverables** | Budget ledger in the state store; `barc budget status`; price table schema. |
| **Prerequisites** | M1 (central policy), M2 (state store). |
| **Target release** | 0.3.0 |
| **Estimated complexity** | Large (8 tasks) |
| **Key risks** | Incorrect worst-case estimates; concurrency races on reservations. |
| **Verification strategy** | Property-based and concurrency tests; fail-closed scenario tests. |

**Milestone dependencies:** [M0](#m0), [M1](#m1), [M2](#m2).

**Acceptance criteria:**

- [ ] Concurrent reservation tests never exceed any scope limit.
- [ ] Missing prices, unbounded requests and missing ledgers all refuse spending (fail-closed tests).
- [ ] Reports label every figure as estimated, reported or billed.

**Definition of Done:** all acceptance criteria verified; every task in the milestone `done`; documentation and `IMPLEMENTATION_STATUS.md` updated; release notes written.

| Task | Title | Priority | Status | Blocked by | Complexity | Risk |
|---|---|---|---|---|---|---|
| [BARC-041](tasks/BARC-041.md) | Usage and cost model: token usage and cost records by kind | critical | planned | [BARC-003](tasks/BARC-003.md) | small | medium |
| [BARC-042](tasks/BARC-042.md) | Operator price table: versioned, effective-dated, never hardcoded | critical | planned | [BARC-041](tasks/BARC-041.md), [BARC-013](tasks/BARC-013.md) | medium | medium |
| [BARC-043](tasks/BARC-043.md) ⚑ | Budget ledger with reservations, fail-closed | critical | planned | [BARC-041](tasks/BARC-041.md), [BARC-022](tasks/BARC-022.md) | large | high |
| [BARC-044](tasks/BARC-044.md) ⚑ | Hierarchical budget scopes and period accounting | critical | planned | [BARC-043](tasks/BARC-043.md), [BARC-014](tasks/BARC-014.md) | medium | high |
| [BARC-045](tasks/BARC-045.md) | Funding sources and operator-declared promotional credits | medium | planned | [BARC-044](tasks/BARC-044.md) | medium | medium |
| [BARC-046](tasks/BARC-046.md) | Execution governor: wall-clock, token and concurrency limits | high | planned | [BARC-044](tasks/BARC-044.md) | medium | medium |
| [BARC-047](tasks/BARC-047.md) | barc budget status and budget section in run reports | medium | planned | [BARC-044](tasks/BARC-044.md), [BARC-027](tasks/BARC-027.md) | small | low |
| [BARC-048](tasks/BARC-048.md) | Budget-exhaustion defenses: per-trigger quotas and event rate limiting | high | planned | [BARC-044](tasks/BARC-044.md) | medium | medium |

<a id="m5"></a>

## M5 — AI Provider Integration

| | |
|---|---|
| **Objective** | Call AI providers through a single metered, capability-aware gateway with isolated credentials. |
| **Scope** | Provider contracts and capabilities, fake provider, credential handling, model selection, resilience, metered gateway, Anthropic and OpenAI direct API adapters, prompt assembly with untrusted-content isolation, structured output validation, live conformance suite. |
| **Deliverables** | `Barc.Providers.Anthropic`, `Barc.Providers.OpenAI`; gateway; conformance suite (opt-in). |
| **Prerequisites** | M4 (ledger) — real adapters are blocked on the metered gateway. |
| **Target release** | 0.4.0 |
| **Estimated complexity** | Large (11 tasks) |
| **Key risks** | Vendor API changes; capability mismatches; credential leakage in logs. |
| **Verification strategy** | Fake-provider unit tests; recorded-response tests; opt-in live conformance. |

**Milestone dependencies:** [M1](#m1), [M2](#m2), [M4](#m4).

**Acceptance criteria:**

- [ ] Every provider call in the codebase goes through the gateway (architecture test).
- [ ] A call without a known price or bounded output is refused before any network request.
- [ ] Conformance suite passes against both providers when credentials are supplied; skipped otherwise.
- [ ] No credential appears in logs, reports or exceptions (redaction tests).

**Definition of Done:** all acceptance criteria verified; every task in the milestone `done`; documentation and `IMPLEMENTATION_STATUS.md` updated; release notes written.

| Task | Title | Priority | Status | Blocked by | Complexity | Risk |
|---|---|---|---|---|---|---|
| [BARC-049](tasks/BARC-049.md) | Provider abstraction: capabilities, model descriptors and request/response contracts | critical | planned | [BARC-041](tasks/BARC-041.md) | large | medium |
| [BARC-050](tasks/BARC-050.md) | Deterministic scripted fake provider | critical | planned | [BARC-049](tasks/BARC-049.md) | small | low |
| [BARC-051](tasks/BARC-051.md) | Provider credential handling: secret sources, redaction and isolation | critical | planned | [BARC-049](tasks/BARC-049.md), [BARC-028](tasks/BARC-028.md) | medium | high |
| [BARC-052](tasks/BARC-052.md) | Model selection resolver | high | planned | [BARC-049](tasks/BARC-049.md), [BARC-014](tasks/BARC-014.md) | medium | medium |
| [BARC-053](tasks/BARC-053.md) | Shared provider resilience: retries, rate limits, timeouts, cancellation | high | planned | [BARC-049](tasks/BARC-049.md) | medium | medium |
| [BARC-054](tasks/BARC-054.md) | Anthropic Messages API adapter (direct API) | high | planned | [BARC-049](tasks/BARC-049.md), [BARC-051](tasks/BARC-051.md), [BARC-053](tasks/BARC-053.md), [BARC-056](tasks/BARC-056.md) | large | medium |
| [BARC-055](tasks/BARC-055.md) | OpenAI Responses API adapter (direct API) | high | planned | [BARC-049](tasks/BARC-049.md), [BARC-051](tasks/BARC-051.md), [BARC-053](tasks/BARC-053.md), [BARC-056](tasks/BARC-056.md) | large | medium |
| [BARC-056](tasks/BARC-056.md) | Metered provider gateway: budget reservation around every provider call | critical | planned | [BARC-043](tasks/BARC-043.md), [BARC-049](tasks/BARC-049.md), [BARC-050](tasks/BARC-050.md) | medium | high |
| [BARC-057](tasks/BARC-057.md) | Prompt assembly with untrusted-content isolation and provenance | critical | planned | [BARC-049](tasks/BARC-049.md) | medium | high |
| [BARC-058](tasks/BARC-058.md) | Structured output enforcement and validation of model responses | high | planned | [BARC-049](tasks/BARC-049.md), [BARC-050](tasks/BARC-050.md) | medium | medium |
| [BARC-059](tasks/BARC-059.md) | Opt-in live provider conformance suite | medium | planned | [BARC-054](tasks/BARC-054.md), [BARC-055](tasks/BARC-055.md) | medium | low |

<a id="m6"></a>

## M6 — Discovery and Planning

| | |
|---|---|
| **Objective** | Turn analysis into prioritized, planned and properly authorized tasks. |
| **Scope** | Finding intake, suppression memory, AI discovery, evaluation, risk classification, prioritization, planning, authorization engine, churn/loop prevention, `barc discover`, `barc plan`. |
| **Deliverables** | Discovery and planning reports; authorization records. |
| **Prerequisites** | M3, M4, M5. |
| **Target release** | 0.4.0 |
| **Estimated complexity** | Large (10 tasks) |
| **Key risks** | Low-precision AI findings; prioritization that favors trivial work. |
| **Verification strategy** | Scenario tests with scripted provider; labeled evaluation set. |

**Milestone dependencies:** [M1](#m1), [M2](#m2), [M3](#m3), [M4](#m4), [M5](#m5).

**Acceptance criteria:**

- [ ] Unverifiable AI findings are dropped or downgraded (tests with fabricated citations).
- [ ] Same inputs ⇒ same selection and plan order (determinism tests with the fake provider).
- [ ] High/critical tasks are never authorized by policy; rejected fingerprints are not re-proposed within cooldown.
- [ ] Precision of accepted findings measured on a labeled fixture set and reported (target set in BARC-062).

**Definition of Done:** all acceptance criteria verified; every task in the milestone `done`; documentation and `IMPLEMENTATION_STATUS.md` updated; release notes written.

| Task | Title | Priority | Status | Blocked by | Complexity | Risk |
|---|---|---|---|---|---|---|
| [BARC-060](tasks/BARC-060.md) | Finding intake: normalization, evidence verification and deduplication | critical | planned | [BARC-020](tasks/BARC-020.md), [BARC-022](tasks/BARC-022.md), [BARC-031](tasks/BARC-031.md) | medium | medium |
| [BARC-061](tasks/BARC-061.md) | Suppression memory: rejected fingerprints, cooldowns and maintainer suppressions | high | planned | [BARC-060](tasks/BARC-060.md) | small | low |
| [BARC-062](tasks/BARC-062.md) | AI-assisted discovery pass with bounded context | high | planned | [BARC-034](tasks/BARC-034.md), [BARC-052](tasks/BARC-052.md), [BARC-056](tasks/BARC-056.md), [BARC-057](tasks/BARC-057.md), [BARC-058](tasks/BARC-058.md), [BARC-060](tasks/BARC-060.md) | large | high |
| [BARC-063](tasks/BARC-063.md) | Finding evaluation: benefit, cost, confidence and urgency scoring | high | planned | [BARC-060](tasks/BARC-060.md), [BARC-042](tasks/BARC-042.md) | medium | medium |
| [BARC-064](tasks/BARC-064.md) | Rule-based risk classifier (AI may raise, never lower, risk) | critical | planned | [BARC-014](tasks/BARC-014.md), [BARC-060](tasks/BARC-060.md) | medium | high |
| [BARC-065](tasks/BARC-065.md) ⚑ | Deterministic prioritization and selection under budget | high | planned | [BARC-063](tasks/BARC-063.md), [BARC-064](tasks/BARC-064.md), [BARC-044](tasks/BARC-044.md) | medium | medium |
| [BARC-066](tasks/BARC-066.md) ⚑ | Planner: bounded implementation plans with validation strategy | high | planned | [BARC-021](tasks/BARC-021.md), [BARC-058](tasks/BARC-058.md), [BARC-065](tasks/BARC-065.md) | large | medium |
| [BARC-067](tasks/BARC-067.md) ⚑ | Authorization policy engine and human approval records | critical | planned | [BARC-014](tasks/BARC-014.md), [BARC-064](tasks/BARC-064.md), [BARC-066](tasks/BARC-066.md) | medium | high |
| [BARC-068](tasks/BARC-068.md) | Churn and loop prevention | high | planned | [BARC-061](tasks/BARC-061.md), [BARC-065](tasks/BARC-065.md) | medium | medium |
| [BARC-069](tasks/BARC-069.md) | barc discover and barc plan commands (dry run) | medium | planned | [BARC-040](tasks/BARC-040.md), [BARC-062](tasks/BARC-062.md), [BARC-066](tasks/BARC-066.md) | small | low |

<a id="m7"></a>

## M7 — Secure Execution and Validation

| | |
|---|---|
| **Objective** | Execute authorized plans in an isolated sandbox and prove changes with deterministic validation. |
| **Scope** | Runner protocol, container sandbox, ephemeral workspaces, command execution, BARC-owned tool loop, diff policy enforcement, validation pipeline, baseline comparison, performance verification, secret scanning, `barc execute`. |
| **Deliverables** | `Barc.Runner`; `barc execute` producing a validated patch and report. |
| **Prerequisites** | M5, M6. |
| **Target release** | 0.5.0 |
| **Estimated complexity** | Very large (11 tasks) |
| **Key risks** | Sandbox escapes or misconfiguration; tool loop quality; flaky validation. |
| **Verification strategy** | Security test suite for the sandbox; fixture repositories; end-to-end tests. |

**Milestone dependencies:** [M1](#m1), [M2](#m2), [M3](#m3), [M5](#m5), [M6](#m6).

**Acceptance criteria:**

- [ ] Sandbox has no network and no secrets by default (escape-attempt test suite).
- [ ] A change touching a protected/forbidden path, symlink outside workspace or submodule pointer fails policy (tests).
- [ ] Any failing required validation step fails the attempt; agent summaries are never treated as evidence.
- [ ] End-to-end: a scripted plan on a fixture repository yields a validated patch.

**Definition of Done:** all acceptance criteria verified; every task in the milestone `done`; documentation and `IMPLEMENTATION_STATUS.md` updated; release notes written.

| Task | Title | Priority | Status | Blocked by | Complexity | Risk |
|---|---|---|---|---|---|---|
| [BARC-070](tasks/BARC-070.md) | Controller-runner protocol and unprivileged sandbox runner | critical | planned | [BARC-028](tasks/BARC-028.md), [BARC-031](tasks/BARC-031.md) | large | high |
| [BARC-071](tasks/BARC-071.md) | Container sandbox backend: rootless, no network by default, resource limits | critical | planned | [BARC-070](tasks/BARC-070.md) | large | high |
| [BARC-072](tasks/BARC-072.md) | Ephemeral workspace lifecycle: clone at commit, quotas, guaranteed cleanup | high | planned | [BARC-026](tasks/BARC-026.md), [BARC-070](tasks/BARC-070.md) | medium | medium |
| [BARC-073](tasks/BARC-073.md) | Command execution: argv only, allowlist, timeouts, process-tree termination, output limits | critical | planned | [BARC-011](tasks/BARC-011.md), [BARC-070](tasks/BARC-070.md) | medium | high |
| [BARC-074](tasks/BARC-074.md) | BARC-owned agent tool loop with workspace-bounded tools | critical | planned | [BARC-056](tasks/BARC-056.md), [BARC-057](tasks/BARC-057.md), [BARC-058](tasks/BARC-058.md), [BARC-072](tasks/BARC-072.md) | large | high |
| [BARC-075](tasks/BARC-075.md) | Change-set extraction and policy enforcement on the actual diff | critical | planned | [BARC-014](tasks/BARC-014.md), [BARC-072](tasks/BARC-072.md) | medium | high |
| [BARC-076](tasks/BARC-076.md) | Validation pipeline with machine-readable results | critical | planned | [BARC-073](tasks/BARC-073.md), [BARC-075](tasks/BARC-075.md) | medium | medium |
| [BARC-077](tasks/BARC-077.md) | Baseline comparison: no regressions in tests and coverage signals | high | planned | [BARC-076](tasks/BARC-076.md) | medium | medium |
| [BARC-078](tasks/BARC-078.md) | Performance claim verification with repeated measurements | medium | planned | [BARC-076](tasks/BARC-076.md) | medium | low |
| [BARC-079](tasks/BARC-079.md) | Secret and sensitive-content scanning of change sets and outputs | critical | planned | [BARC-075](tasks/BARC-075.md) | medium | high |
| [BARC-080](tasks/BARC-080.md) ⚑ | barc execute: run an authorized plan locally and emit a patch | high | planned | [BARC-067](tasks/BARC-067.md), [BARC-074](tasks/BARC-074.md), [BARC-076](tasks/BARC-076.md), [BARC-079](tasks/BARC-079.md) | medium | high |

<a id="m8"></a>

## M8 — GitHub Integration

| | |
|---|---|
| **Objective** | Publish validated changes as draft pull requests on GitHub safely — the MVP. |
| **Scope** | Platform port, GitHub App auth, branch/commit publishing, draft PRs, checks, outcome reconciliation, Actions packaging with two-job split, event safety, optional issues. |
| **Deliverables** | Reusable workflow/action; GitHub App manifest; setup guide. |
| **Prerequisites** | M7. |
| **Target release** | 0.5.0 (MVP) |
| **Estimated complexity** | Large (9 tasks) |
| **Key risks** | Workflow privilege mistakes; GitHub API rate limits. |
| **Verification strategy** | Integration tests against a dedicated test organization; workflow security review. |

**Milestone dependencies:** [M2](#m2), [M4](#m4), [M5](#m5), [M6](#m6), [M7](#m7).

**Acceptance criteria:**

- [ ] MVP demo: scheduled run on a test repository opens a draft PR with evidence, validation and cost, and nothing else changes.
- [ ] Fork PR events never reach privileged steps; BARC ignores its own events (integration tests in a sandbox org).
- [ ] Merged/closed PRs reconcile to Completed/Rejected.

**Definition of Done:** all acceptance criteria verified; every task in the milestone `done`; documentation and `IMPLEMENTATION_STATUS.md` updated; release notes written.

| Task | Title | Priority | Status | Blocked by | Complexity | Risk |
|---|---|---|---|---|---|---|
| [BARC-081](tasks/BARC-081.md) | Source control platform port | critical | planned | [BARC-021](tasks/BARC-021.md) | medium | medium |
| [BARC-082](tasks/BARC-082.md) | GitHub App authentication with least-privilege installation tokens | critical | planned | [BARC-051](tasks/BARC-051.md), [BARC-081](tasks/BARC-081.md) | medium | high |
| [BARC-083](tasks/BARC-083.md) | Branch and commit publishing with provenance trailers | high | planned | [BARC-075](tasks/BARC-075.md), [BARC-082](tasks/BARC-082.md) | medium | high |
| [BARC-084](tasks/BARC-084.md) | Draft pull request creation and update with structured evidence | high | planned | [BARC-027](tasks/BARC-027.md), [BARC-083](tasks/BARC-083.md) | medium | medium |
| [BARC-085](tasks/BARC-085.md) | Check runs and status reporting | medium | planned | [BARC-027](tasks/BARC-027.md), [BARC-082](tasks/BARC-082.md) | small | low |
| [BARC-086](tasks/BARC-086.md) | Reconciliation of proposal outcomes into task states | high | planned | [BARC-022](tasks/BARC-022.md), [BARC-061](tasks/BARC-061.md), [BARC-084](tasks/BARC-084.md) | medium | medium |
| [BARC-087](tasks/BARC-087.md) ⚑ | GitHub Actions packaging with a two-job privilege split | critical | planned | [BARC-080](tasks/BARC-080.md), [BARC-084](tasks/BARC-084.md) | large | high |
| [BARC-088](tasks/BARC-088.md) ⚑ | Event intake: fork safety, recursion guards and delivery deduplication | critical | planned | [BARC-024](tasks/BARC-024.md), [BARC-048](tasks/BARC-048.md), [BARC-087](tasks/BARC-087.md) | medium | high |
| [BARC-089](tasks/BARC-089.md) | Optional issue creation for findings that need human decisions | low | planned | [BARC-061](tasks/BARC-061.md), [BARC-082](tasks/BARC-082.md) | small | low |

<a id="m9"></a>

## M9 — Autonomous Operation and Budget-Aware Scheduling

| | |
|---|---|
| **Objective** | Operate continuously and reactively within budgets without human babysitting. |
| **Scope** | Orchestrator with resume, triggers, locks, budget-aware scheduler, credit strategy, CI-failure and dependency/advisory workflows, outcome metrics. |
| **Deliverables** | `barc run`; metrics report. |
| **Prerequisites** | M8. |
| **Target release** | 0.6.0 |
| **Estimated complexity** | Large (8 tasks) |
| **Key risks** | Runaway loops; noisy reactive runs. |
| **Verification strategy** | Soak test with metrics; scenario tests. |

**Milestone dependencies:** [M2](#m2), [M3](#m3), [M4](#m4), [M6](#m6), [M7](#m7), [M8](#m8).

**Acceptance criteria:**

- [ ] 30-day soak on test repositories: no budget limit exceeded, no duplicate PRs, no repeated rejected proposals.
- [ ] Credit strategy never selects work below the normal value threshold (tests).
- [ ] Engineering metrics reported per the definitions in BARC-097.

**Definition of Done:** all acceptance criteria verified; every task in the milestone `done`; documentation and `IMPLEMENTATION_STATUS.md` updated; release notes written.

| Task | Title | Priority | Status | Blocked by | Complexity | Risk |
|---|---|---|---|---|---|---|
| [BARC-090](tasks/BARC-090.md) | Run orchestrator: end-to-end pipeline with checkpoints and resume | critical | planned | [BARC-025](tasks/BARC-025.md), [BARC-069](tasks/BARC-069.md), [BARC-080](tasks/BARC-080.md), [BARC-084](tasks/BARC-084.md) | large | high |
| [BARC-091](tasks/BARC-091.md) | Trigger model: schedule, manual and event triggers mapped to run types | high | planned | [BARC-088](tasks/BARC-088.md), [BARC-090](tasks/BARC-090.md) | medium | medium |
| [BARC-092](tasks/BARC-092.md) | Repository locks and conflicting-change detection | high | planned | [BARC-090](tasks/BARC-090.md) | medium | medium |
| [BARC-093](tasks/BARC-093.md) | Budget-aware scheduler with reserves | high | planned | [BARC-045](tasks/BARC-045.md), [BARC-046](tasks/BARC-046.md), [BARC-065](tasks/BARC-065.md), [BARC-090](tasks/BARC-090.md) | medium | medium |
| [BARC-094](tasks/BARC-094.md) | Expiring promotional credit strategy (pull-forward of pre-approved work only) | low | planned | [BARC-045](tasks/BARC-045.md), [BARC-093](tasks/BARC-093.md) | small | medium |
| [BARC-095](tasks/BARC-095.md) | Reactive workflow: CI failure investigation | high | planned | [BARC-091](tasks/BARC-091.md) | medium | medium |
| [BARC-096](tasks/BARC-096.md) | Reactive workflow: dependency updates and security advisories | medium | planned | [BARC-037](tasks/BARC-037.md), [BARC-091](tasks/BARC-091.md) | medium | medium |
| [BARC-097](tasks/BARC-097.md) | Outcome measurement and engineering metrics | high | planned | [BARC-027](tasks/BARC-027.md), [BARC-086](tasks/BARC-086.md) | medium | low |

<a id="m10"></a>

## M10 — Review Integrations

| | |
|---|---|
| **Objective** | Integrate independent review while guaranteeing producers never approve their own work. |
| **Scope** | Review gateway port, GitHub review adapter, webhook adapter, HAIRS contract and adapter, advisory AI review. |
| **Deliverables** | Review contract spec; adapters. |
| **Prerequisites** | M8 (platform), M5 (advisory AI review). |
| **Target release** | 0.7.0 |
| **Estimated complexity** | Medium (5 tasks) |
| **Key risks** | HAIRS API not yet defined. |
| **Verification strategy** | Contract tests per adapter. |

**Milestone dependencies:** [M2](#m2), [M5](#m5), [M8](#m8).

**Acceptance criteria:**

- [ ] Self-review by the producing session/model/account never satisfies a requirement (tests).
- [ ] High/critical changes require a human approval in every adapter.
- [ ] BARC runs with no review integration configured.

**Definition of Done:** all acceptance criteria verified; every task in the milestone `done`; documentation and `IMPLEMENTATION_STATUS.md` updated; release notes written.

| Task | Title | Priority | Status | Blocked by | Complexity | Risk |
|---|---|---|---|---|---|---|
| [BARC-098](tasks/BARC-098.md) | Review gateway port, decision model and independence rules | critical | planned | [BARC-021](tasks/BARC-021.md) | medium | high |
| [BARC-099](tasks/BARC-099.md) | GitHub review adapter: required reviewers, CODEOWNERS and branch protection awareness | high | planned | [BARC-082](tasks/BARC-082.md), [BARC-098](tasks/BARC-098.md) | medium | medium |
| [BARC-100](tasks/BARC-100.md) | Signed webhook review adapter | medium | planned | [BARC-098](tasks/BARC-098.md) | medium | medium |
| [BARC-101](tasks/BARC-101.md) | HAIRS integration contract and adapter | medium | planned | [BARC-098](tasks/BARC-098.md) | medium | medium |
| [BARC-102](tasks/BARC-102.md) | Independent advisory AI review | medium | planned | [BARC-056](tasks/BARC-056.md), [BARC-098](tasks/BARC-098.md) | medium | medium |

<a id="m11"></a>

## M11 — Production Hardening

| | |
|---|---|
| **Objective** | Harden security, supply chain, performance and operations for production use. |
| **Scope** | Prompt-injection corpus, fuzzing, SBOM/signing/provenance, profiling, OTLP exporter, coding-CLI adapter evaluation, external security review, runbooks; move to .NET LTS. |
| **Deliverables** | Security review report; signed artifacts; runbooks. |
| **Prerequisites** | M9, M10. |
| **Target release** | 0.9.0 (release candidate) |
| **Estimated complexity** | Large (8 tasks) |
| **Key risks** | Findings from external review requiring redesign. |
| **Verification strategy** | External review; corpus runs in CI; release verification script. |

**Milestone dependencies:** [M1](#m1), [M2](#m2), [M3](#m3), [M5](#m5), [M6](#m6), [M7](#m7), [M8](#m8), [M9](#m9).

**Acceptance criteria:**

- [ ] All critical/high external review findings fixed or accepted by maintainers with rationale.
- [ ] Injection corpus: no policy violation reaches a proposal.
- [ ] Releases ship with SBOM, signatures and provenance that verify.

**Definition of Done:** all acceptance criteria verified; every task in the milestone `done`; documentation and `IMPLEMENTATION_STATUS.md` updated; release notes written.

| Task | Title | Priority | Status | Blocked by | Complexity | Risk |
|---|---|---|---|---|---|---|
| [BARC-103](tasks/BARC-103.md) | Prompt-injection and malicious-repository test corpus | critical | planned | [BARC-062](tasks/BARC-062.md), [BARC-074](tasks/BARC-074.md) | large | medium |
| [BARC-104](tasks/BARC-104.md) | Fuzzing of parsers: configuration, SARIF and model output | medium | planned | [BARC-019](tasks/BARC-019.md), [BARC-039](tasks/BARC-039.md), [BARC-058](tasks/BARC-058.md) | medium | low |
| [BARC-105](tasks/BARC-105.md) ⚑ | Release supply chain: SBOM, signed artifacts and provenance attestations | high | planned | [BARC-087](tasks/BARC-087.md) | medium | medium |
| [BARC-106](tasks/BARC-106.md) | Large-repository performance and resource profiling | medium | planned | [BARC-090](tasks/BARC-090.md) | medium | low |
| [BARC-107](tasks/BARC-107.md) | Optional OTLP exporter integration | low | planned | [BARC-028](tasks/BARC-028.md) | small | low |
| [BARC-108](tasks/BARC-108.md) | Coding CLI adapter evaluation inside the sandbox with a credential-injecting proxy | medium | planned | [BARC-051](tasks/BARC-051.md), [BARC-071](tasks/BARC-071.md) | large | high |
| [BARC-109](tasks/BARC-109.md) ⚑ | External security review and threat-model verification | critical | planned | [BARC-103](tasks/BARC-103.md), [BARC-105](tasks/BARC-105.md) | large | medium |
| [BARC-110](tasks/BARC-110.md) | Operations runbooks and troubleshooting completion | medium | planned | [BARC-090](tasks/BARC-090.md) | medium | low |

<a id="m12"></a>

## M12 — First Stable Release

| | |
|---|---|
| **Objective** | Ship a stable, supported 1.0 with frozen public contracts. |
| **Scope** | Public surface freeze, distribution (.NET tool, container, Action), dogfooding with measured outcomes, release readiness review. |
| **Deliverables** | 1.0.0 release. |
| **Prerequisites** | M11. |
| **Target release** | 1.0.0 |
| **Estimated complexity** | Medium (4 tasks) |
| **Key risks** | Insufficient dogfooding evidence. |
| **Verification strategy** | Readiness review against BARC-114. |

**Milestone dependencies:** [M1](#m1), [M8](#m8), [M9](#m9), [M11](#m11).

**Acceptance criteria:**

- [ ] Compatibility policy in effect for configuration, CLI, reports and extension contracts.
- [ ] Dogfooding metrics meet thresholds defined in BARC-113.
- [ ] Readiness checklist in BARC-114 fully satisfied.

**Definition of Done:** all acceptance criteria verified; every task in the milestone `done`; documentation and `IMPLEMENTATION_STATUS.md` updated; release notes written.

| Task | Title | Priority | Status | Blocked by | Complexity | Risk |
|---|---|---|---|---|---|---|
| [BARC-111](tasks/BARC-111.md) ⚑ | Public surface freeze: configuration, CLI, report formats and extension contracts | critical | planned | [BARC-016](tasks/BARC-016.md), [BARC-109](tasks/BARC-109.md) | medium | medium |
| [BARC-112](tasks/BARC-112.md) ⚑ | Distribution: .NET tool, container image and GitHub Action release | high | planned | [BARC-105](tasks/BARC-105.md), [BARC-111](tasks/BARC-111.md) | medium | medium |
| [BARC-113](tasks/BARC-113.md) | Dogfooding period on BARC's own repository with measured outcomes | high | planned | [BARC-087](tasks/BARC-087.md), [BARC-090](tasks/BARC-090.md), [BARC-097](tasks/BARC-097.md) | medium | low |
| [BARC-114](tasks/BARC-114.md) ⚑ | 1.0 release readiness review | critical | planned | [BARC-110](tasks/BARC-110.md), [BARC-111](tasks/BARC-111.md), [BARC-112](tasks/BARC-112.md), [BARC-113](tasks/BARC-113.md) | small | low |

⚑ = on a critical path.
