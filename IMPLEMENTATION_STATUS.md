# Implementation status

> **Status:** Authoritative record of what exists. Last updated: 2026-11-30 · Version `0.1.0-alpha.0` ·
> Milestone M0 (Project Foundation) in progress. Nothing is marked complete unless its acceptance criteria were
> verified.

## 1. Completed bootstrap work

| Task | Work | Verification |
|---|---|---|
| [BARC-001](docs/roadmap/tasks/BARC-001.md) | Repository skeleton, Apache-2.0 license, governance documents | Inspection; link tests |
| [BARC-002](docs/roadmap/tasks/BARC-002.md) | .NET 11 solution, warnings-as-errors, analyzers, central package management, lock files, source mapping | `dotnet build -c Release` 0 warnings; locked restore; `dotnet format --verify-no-changes` clean |
| [BARC-003](docs/roadmap/tasks/BARC-003.md) | `Barc.Core`: task lifecycle with actor rules, finding model, money/cost kinds, provider taxonomy | 81 unit tests |
| [BARC-004](docs/roadmap/tasks/BARC-004.md) | `Barc.Configuration`: schema v1 loader, hostile-YAML scanner, semantic validator, JSON Schema, examples | 105 tests incl. schema/validator agreement |
| [BARC-005](docs/roadmap/tasks/BARC-005.md) | `barc --help`, `barc version [--json]`, `barc config validate [--path] [--json]`, exit-code contract | 9 in-process CLI tests |
| [BARC-007](docs/roadmap/tasks/BARC-007.md) | Architecture docs, 16 ADRs, threat model, roadmap M0–M12, 114 task files, `tasks.json` | Repository tests |
| [BARC-008](docs/roadmap/tasks/BARC-008.md) | Consistency tests: task front matter, sections, dependency graph, index, roadmap rows, links, status lines | 10 repository tests |

**In progress:** [BARC-006](docs/roadmap/tasks/BARC-006.md) — the CI workflow is written and every step was run
locally on Linux, but its first run on GitHub (Linux, Windows, macOS) has not been observed yet.

**Build and test results (Linux x64, .NET SDK 11.0.100, 2026-11-30):** `dotnet build Barc.slnx -c Release` —
0 warnings, 0 errors; `dotnet test --solution Barc.slnx -c Release` — **205 passed, 0 failed** (Core 81,
Configuration 105, CLI 9, Repository 10); `dotnet format --verify-no-changes` clean; locked restore succeeds;
`barc config validate` accepts BARC's own configuration. Windows and macOS have not been verified yet.

## 2. What BARC can do today

- Validate `.barc/config.yaml` (schema v1) with stable diagnostics, line/column locations and JSON output.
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

- **Total:** 114 tasks — 7 `done`, 1 `in-progress`, 106 `planned`. Machine-readable: [docs/roadmap/tasks.json](docs/roadmap/tasks.json).
- **M0 remaining:** BARC-006 (observe first green CI run), [BARC-009](docs/roadmap/tasks/BARC-009.md) (repository
  protections — needs a maintainer with admin rights), [BARC-010](docs/roadmap/tasks/BARC-010.md) (code of conduct —
  needs an enforcement contact).
- **Critical path to MVP:** BARC-011 → 020 → 022 → 043 → 044 → 065 → 066 → 067 → 080 → 087 → 088
  (see [roadmap](docs/roadmap/roadmap.md#critical-path)).

## 5. Known limitations of the bootstrap

1. Schema binding errors (`CFG0007`: unknown key, wrong type) stop at the first error; semantic errors are all reported.
2. Diagnostics about *absent* keys (e.g. `paths.allowed` required when execution is enabled) carry a path but no
   line/column.
3. Path patterns are checked for safety but not yet matched against files (matching semantics: BARC-011).
4. `capabilities.discovery` defaults to `true` but has no effect yet (no `CFG0200` warning to avoid noise on every file).
5. Explicit `repository.include: []` is treated like the default `["**"]`.
6. Logging goes to the process console's standard error; in-process callers cannot redirect it (CLI tests capture
   results and diagnostics, not logs).
7. Exit code `4` (not supported) is defined but not yet emitted by any command.
8. The CI matrix has not run on GitHub yet; cross-platform behavior is unverified outside Linux.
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

1. Push and observe CI on all three operating systems; then complete BARC-009 (branch protection with required checks).
2. Maintainers review ADRs 0001–0016 and decide D1 and D2.
3. Start **[BARC-011](docs/roadmap/tasks/BARC-011.md) — glob path matcher**: it is first on the critical path, small
   enough for one session, security-relevant, and unblocks policy (BARC-014), fingerprints (BARC-020) and the
   workspace (BARC-031).
4. In parallel (off the critical path): BARC-013 (central policy), BARC-021 (task aggregate), BARC-041 (usage/cost model).
