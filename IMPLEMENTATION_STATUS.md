# Implementation status

> **Status:** Authoritative record of what exists. Last updated: 2026-11-30 · Version `0.1.0-alpha.0` ·
> Milestone M0 (Project Foundation) nearly complete; M1 and M2 started. Nothing is marked complete unless its acceptance criteria were
> verified.

## 1. Completed bootstrap work

| Task | Work | Verification |
|---|---|---|
| [BARC-001](docs/roadmap/tasks/BARC-001.md) | Repository skeleton, Apache-2.0 license, governance documents | Inspection; link tests |
| [BARC-002](docs/roadmap/tasks/BARC-002.md) | .NET 11 solution, warnings-as-errors, analyzers, central package management, lock files, source mapping | `dotnet build -c Release` 0 warnings; locked restore; `dotnet format --verify-no-changes` clean |
| [BARC-003](docs/roadmap/tasks/BARC-003.md) | `Barc.Core`: task lifecycle with actor rules, finding model, money/cost kinds, provider taxonomy | 81 unit tests |
| [BARC-004](docs/roadmap/tasks/BARC-004.md) | `Barc.Configuration`: schema v1 loader, hostile-YAML scanner, semantic validator, JSON Schema, examples | 105 tests incl. schema/validator agreement |
| [BARC-005](docs/roadmap/tasks/BARC-005.md) | `barc --help`, `barc version [--json]`, `barc config validate [--path] [--json]`, exit-code contract | 9 in-process CLI tests |
| [BARC-006](docs/roadmap/tasks/BARC-006.md) | CI workflow: Linux, Windows, macOS; SHA-pinned actions; locked restore; format check | First GitHub run green on all three OS, 205/205 tests each |
| [BARC-007](docs/roadmap/tasks/BARC-007.md) | Architecture docs, 16 ADRs, threat model, roadmap M0–M12, 114 task files, `tasks.json` | Repository tests |
| [BARC-011](docs/roadmap/tasks/BARC-011.md) | `Barc.Core.Paths`: path pattern matcher (syntax v1), `RepositoryPath`, `WritablePathPolicy` (protected > forbidden > allowed), protected git files at any depth (ADR-0017) | 64-row conformance corpus, property and performance tests; `CFG0106` for unsupported syntax |
| [BARC-020](docs/roadmap/tasks/BARC-020.md) | Finding fingerprint algorithm v1: `FindingFingerprinter`, `FingerprintInput`, `EvidenceKeys`; hand-written canonical encoding, no line numbers | Golden vectors from an independent Python implementation (17 fingerprints, 12 evidence keys); invariance and sensitivity tests |
| [BARC-021](docs/roadmap/tasks/BARC-021.md) | Complete task aggregate: origin, plan revisions, authorization records bound to plan revision and snapshot, numbered attempts, risk history, event replay (`Rehydrate`) | Per-invariant tests, rehydration round-trip, corruption detection (gap, reorder, forged authorization, post-terminal event) |
| [BARC-022](docs/roadmap/tasks/BARC-022.md) | State store port (`Barc.Core.Persistence`), `Barc.Persistence.Sqlite` (WAL, STRICT tables, append-only event rows, hash-verified migrations, user-only file permissions), in-memory store, location rules | Shared contract suite for both stores; migration tests (fresh, upgrade, tampered, newer); concurrency; real process-kill crash test; architecture test |
| [BARC-041](docs/roadmap/tasks/BARC-041.md) | Usage and cost model: `TokenUsage` (nullable, non-overlapping components), `UsageDimension`, `CostRecord` (kind invariants), `CostSummary` (never mixes kinds or currencies) | Unit tests per invariant; API test that no cross-kind total exists |
| [BARC-043](docs/roadmap/tasks/BARC-043.md) | Append-only budget ledger: reserve/commit/release, overrun blocking, expired leases count as spent, operator-only initialize/release-expired/acknowledge/adjust, idempotent operations, in-memory and SQLite storage | Shared contract suite on both storages; 100 concurrent reservations vs. room for 10 → exactly 10; reopen; lost store; append-only triggers |
| [BARC-013](docs/roadmap/tasks/BARC-013.md) | Central operator policy: `barc-policy.yaml` schema v1, explicit source only (`--policy`, `BARC_POLICY_FILE`), built-in conservative default, rejection inside the repository (symlinks resolved), credential references by env name only, narrowing-only overrides, canonical content hash; `barc policy validate`; shared `StrictYaml` reader | Policy loader, precedence, no-implicit-lookup, symlink, hash and CLI tests; example ↔ JSON Schema conformance |
| [BARC-014](docs/roadmap/tasks/BARC-014.md) | Effective policy = built-in ∩ central ∩ repository with per-value provenance, narrowing warnings (`POL1xxx`), currency-mismatch error, per-repository overrides matched on a controller-supplied identity; JSON rendering | Table tests per dimension; 1,000-combination property test; golden snapshot of the examples |
| [BARC-044](docs/roadmap/tasks/BARC-044.md) | Budget scopes: `BudgetPlanner` (task, run, per-repository UTC day and month; provider and organization totals when central policy sets them; token scopes), reserve fraction for proactive work, `BudgetGate` reserving money and tokens atomically from the caller's view; `EffectivePolicy.ToBudgetLimits()` | UTC boundary, leap-day and offset tests; layer-intersection table; fail-closed and reserve-fraction tests against the ledger; provider-only and cross-repository organization totals |
| [BARC-042](docs/roadmap/tasks/BARC-042.md) | Operator price table: schema v1, loader (`PRC0xxx`, 1 MiB, rejected inside the repository), half-open UTC intervals without overlap, lookup with explicit unknown reasons, `CostEstimator` rounding up and refusing unpriced or unknown usage; fictitious example | Lookup boundary, overlap, timestamp, estimation (1 token, 1M, huge, sub-micro, reasoning split) tests; example ↔ schema; no-literal test |
| [BARC-026](docs/roadmap/tasks/BARC-026.md) | Repository snapshots: `CommitId` (40/64 hex), `RepositorySnapshot` with `snap1:` id over repository, branch, commit, configuration and policy hashes; `ConfigurationHash` over `.barc/config.yaml` and `.barc/tasks/**`; `StalenessEvaluator` (`Fresh` / `StaleButCompatible` / `Stale`, fail closed); the task aggregate accepts only `snap1:` ids | Golden snapshot-id and configuration-hash vectors from an independent Python computation; table-driven evaluator tests; invalid commit, branch and hash tests |
| [BARC-008](docs/roadmap/tasks/BARC-008.md) | Consistency tests: task front matter, sections, dependency graph, index, roadmap rows, links, status lines | 10 repository tests |

**Build and test results (Linux x64, .NET SDK 11.0.100, 2026-11-30):** `dotnet build Barc.slnx -c Release` —
0 warnings, 0 errors; `dotnet test --solution Barc.slnx -c Release` — **205 passed, 0 failed** (Core 81,
Configuration 105, CLI 9, Repository 10); `dotnet format --verify-no-changes` clean; locked restore succeeds;
`barc config validate` accepts BARC's own configuration. CI on GitHub (Linux, Windows, macOS): 205/205 tests on each.

## 2. What BARC can do today

- Validate `.barc/config.yaml` (schema v1) with stable diagnostics, line/column locations and JSON output.
- Validate the central operator policy (`barc policy validate`, `--policy`, `BARC_POLICY_FILE`); without one, the
  built-in conservative policy applies.
- Compute the effective policy for a repository with provenance (library API; no command shows it until
  `barc config explain`, BARC-015, and nothing enforces it until execution and budgets are wired).
- Load an operator price table and estimate costs fail-closed (library API; used by the provider gateway once
  BARC-056 lands).
- Plan budget scopes for a call (task, run, UTC day and month per repository, tokens) and reserve against all of
  them (library API).
- Account for spending in an append-only, fail-closed budget ledger (library API; not yet connected to provider
  calls, which arrive with the metered gateway, BARC-056).
- Persist findings, tasks (as replayable event rows) and key/values in SQLite with transactions and optimistic
  concurrency (library API; no CLI command uses state until BARC-029).
- Model engineering tasks with enforced lifecycle, plan, authorization, attempt and risk rules, replayable from
  their events (library API in `Barc.Core.Tasks`; persisted by the state store).
- Identify repository snapshots and decide whether work bound to one is still valid after the branch moved
  (library API in `Barc.Core.Repositories`; called before execution once the workspace, BARC-031, lands).
- Compute stable finding fingerprints (library API in `Barc.Core.Findings`; consumed by finding intake once BARC-060 lands).
- Match repository paths against patterns and decide write permission (library API in `Barc.Core.Paths`; used by
  configuration validation today, by policy and change-set enforcement once BARC-014 and BARC-075 land).
- Nothing else. BARC 0.1 does not analyze repositories, call AI providers, spend money, execute commands, modify
  files, or talk to GitHub. Configuration keys for those capabilities are validated and, where enabled, produce a
  `CFG0200` "not implemented" warning.

## 3. Planned functionality

| Milestone | Capability | Release |
|---|---|---|
| M1 | Central policy, effective policy, path matching, task definition files, schema migration | 0.2 |
| M2 | SQLite state store, audit log, idempotency, resumable runs, run reports | 0.2 |
| M3 | Deterministic analysis, SARIF import, `barc analyze` | 0.3 |
| M4 | Budget ledger, price tables, fail-closed enforcement | 0.3 |
| M5 | Provider gateway; Anthropic and OpenAI direct API adapters | 0.4 |
| M6 | AI discovery, prioritization, planning, authorization | 0.4 |
| M7 | Sandbox runner, tool loop, diff policy, validation pipeline | 0.5 |
| M8 | GitHub App, draft PRs, Actions packaging — **MVP** | 0.5 |
| M9 | Orchestration, triggers, budget-aware scheduling, reactive workflows, metrics | 0.6 |
| M10 | Review integrations (GitHub reviews, webhook, HAIRS) | 0.7 |
| M11 | Hardening, supply chain, external security review | 0.9 |
| M12 | Stable 1.0 | 1.0 |

## 4. Outstanding tasks

- **Total:** 114 tasks — 19 `done`, 95 `planned`. Machine-readable: [docs/roadmap/tasks.json](docs/roadmap/tasks.json).
- **M0 remaining:** [BARC-009](docs/roadmap/tasks/BARC-009.md) (repository
  protections — needs a maintainer with admin rights), [BARC-010](docs/roadmap/tasks/BARC-010.md) (code of conduct —
  needs an enforcement contact).
- **Critical path to MVP:** ~~BARC-011~~ → ~~020~~ → ~~022~~ → ~~043~~ → ~~044~~ → 065 → 066 → 067 → 080 → 087 → 088
  (see [roadmap](docs/roadmap/roadmap.md#critical-path)).

## 5. Known limitations of the bootstrap

1. Schema binding errors (`CFG0007`: unknown key, wrong type) stop at the first error; semantic errors are all reported.
2. Diagnostics about *absent* keys (e.g. `paths.allowed` required when execution is enabled) carry a path but no
   line/column.
3. Path patterns are matched (BARC-011) but not yet applied to real files: analysis scope and change-set
   enforcement arrive with BARC-031 and BARC-075. Patterns are ASCII-only (Unicode normalization is unavailable
   under invariant globalization; see BARC-011 implementation notes).
4. `capabilities.discovery` defaults to `true` but has no effect yet (no `CFG0200` warning to avoid noise on every file).
5. Explicit `repository.include: []` is treated like the default `["**"]`.
6. Logging goes to the process console's standard error; in-process callers cannot redirect it (CLI tests capture
   results and diagnostics, not logs).
7. Exit code `4` (not supported) is defined but not yet emitted by any command.
8. Provider and organization budget totals (central `providers[].budget`, `organization.budget`) aggregate only
   across repositories that share one ledger (state store); separate state stores keep separate totals.
9. `SecretPatterns` is a heuristic for configuration values only; it is not a secret scanner (BARC-079).

## 6. Unresolved decisions requiring human input

| # | Decision | Context | Recommendation |
|---|---|---|---|
| D1 | Where the state store lives for GitHub Actions runs | [ADR-0014](docs/decisions/0014-persistence-strategy.md) (Proposed) | Operator-provided durable storage for production; Actions cache as best-effort evaluation default; ledger loss fail-closed. Needed before BARC-087. |
| D2 | Code of conduct and enforcement contact | [BARC-010](docs/roadmap/tasks/BARC-010.md) | Contributor Covenant 2.1 with a project-owned contact address |
| D3 | Ownership of the official BARC GitHub App and release signing identity | [ADR-0013](docs/decisions/0013-github-authentication-and-privilege-split.md), [BARC-105](docs/roadmap/tasks/BARC-105.md) | Organization-owned App; keyless signing with GitHub OIDC (Sigstore) |
| D4 | Platform for 1.0 | [ADR-0003](docs/decisions/0003-dotnet-platform-and-assembly-layout.md) | Stay on .NET 11 now; move to .NET 12 LTS before 1.0 |
| D5 | Whether vendor coding CLIs / agent SDKs may be used, and under which billing terms | [ADR-0007](docs/decisions/0007-provider-integration-taxonomy.md), [BARC-108](docs/roadmap/tasks/BARC-108.md) | Only after BARC-108 shows sandboxed, proxy-injected credentials and budget observability; operators must confirm vendor terms for subscription use |
| D6 | HAIRS integration contract owner and timeline | [BARC-101](docs/roadmap/tasks/BARC-101.md) | Spec-first, jointly owned; BARC side waits for a published HAIRS API |
| D7 | Whether JSON Schema validation of model output may add `JsonSchema.Net` as a runtime dependency | [BARC-058](docs/roadmap/tasks/BARC-058.md), [ADR-0004](docs/decisions/0004-dependency-and-supply-chain-policy.md) | Decide by ADR when BARC-058 starts; prefer a small typed validator if the schemas stay simple |
| D8 | NuGet package ID prefix reservation and name/trademark check for "BARC" | Distribution ([BARC-112](docs/roadmap/tasks/BARC-112.md)) | Reserve the `Barc.` prefix before the first public package |
| D9 | Whether a repository may *require* a central policy | [configuration.md](docs/architecture/configuration.md) §7 | Yes, via a future key (BARC-013) |

## 7. Recommended next steps

1. Complete BARC-009: protect `main` and require the three CI jobs (CI is green on all of them).
2. Maintainers review ADRs 0001–0017 and decide D1 and D2.
3. Next on the critical path: [BARC-065](docs/roadmap/tasks/BARC-065.md) (prioritization under budget) still waits
   on finding evaluation and risk classification, which need finding intake. The unblocked path there is
   ~~BARC-026~~ (snapshot identity, done) → **[BARC-031](docs/roadmap/tasks/BARC-031.md) — read-only
   workspace**, now unblocked → [BARC-060](docs/roadmap/tasks/BARC-060.md) (finding intake). Decision D1 (where the
   store lives in CI) is still needed before BARC-087.
4. In parallel (off the critical path): BARC-023 (audit log), BARC-024 (run identity) and BARC-049 (provider abstraction, which BARC-056 needs together with the ledger and price table).
