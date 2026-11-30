# Changelog

All notable changes to this project are documented in this file.
The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to
[Semantic Versioning](https://semver.org/spec/v2.0.0.html) as described in
[the release and versioning policy](docs/governance/release-and-versioning.md).

## [Unreleased]

Bootstrap of the project foundation (milestone M0). Version `0.1.0-alpha.0`; no release has been published.

### Added

- Provider and organization budget scopes (BARC-044 follow-up): optional central-policy keys
  `providers[].budget.limits.{daily,monthly}` and `organization.budget.limits.{daily,monthly}` (additive, no schema
  version bump; content hashes of policies without them are unchanged); `provider:<id>/…` and `organization:<id>/…`
  UTC day and month scopes planned only when configured; `BudgetContext.ProviderId`; `POL0112`.
- Repository snapshots (BARC-026): `Barc.Core.Repositories` with `CommitId` (40 or 64 hex characters),
  `RepositorySnapshot` and its `snap1:` `SnapshotId` over repository, branch, commit, configuration hash and policy
  hash; `ConfigurationHash` over `.barc/config.yaml` and `.barc/tasks/**`; `StalenessEvaluator` returning `Fresh`,
  `StaleButCompatible` or `Stale` (fail closed when changed paths are unknown).
- Operator price table (BARC-042): `barc-prices` schema v1 (`schemas/barc-prices.v1.schema.json`), `PriceTableLoader`
  with `PRC0xxx` diagnostics, `PriceTable` lookup over half-open UTC intervals with explicit unknown reasons, and
  `CostEstimator`, which rounds up and treats unpriced or unknown usage as unknown, never zero. Fictitious example in
  `examples/policy/prices.yaml`.
- Budget scopes (BARC-044): `BudgetPlanner` derives task, run, per-repository UTC day and month scopes (and token
  scopes) with effective limits; proactive work leaves `reserve_fraction` of day and month limits for reactive work;
  `BudgetGate` reserves money and tokens and releases money if tokens are denied; `EffectivePolicy.ToBudgetLimits()`.
- Effective policy (BARC-014): `EffectivePolicyResolver` combines built-in invariants, central policy (with matching
  per-repository overrides) and repository configuration into an `EffectivePolicy` whose every value records the
  deciding layer and key; narrowing produces `POL1xxx` warnings, currency mismatches are errors; `EffectivePolicyJson`
  renders it deterministically.
- Central operator policy (BARC-013): `barc-policy.yaml` schema v1 (`schemas/barc-policy.v1.schema.json`), loaded
  only from the global `--policy` option or `BARC_POLICY_FILE` and rejected inside the analyzed repository;
  built-in conservative policy otherwise; credential references by environment variable name only;
  narrowing-only per-repository overrides; canonical content hash; `barc policy validate [--path] [--repository]
  [--json]`; `POL0xxx` diagnostic codes.
- Budget ledger (BARC-043): `IBudgetLedger` with atomic multi-scope reservations, commits that record overruns in
  full and block the scope until an operator acknowledges, expired leases that keep counting as spent, idempotent
  operations, and operator-only initialization; in-memory and SQLite storages (migration `0002_budget_ledger.sql`,
  append-only tables).
- Usage and cost model (BARC-041): `TokenUsage` with nullable, non-overlapping components (unknown is never
  zero), `UsageDimension`, `CostRecord` with kind-specific invariants, and `CostSummary`, which never totals
  across cost kinds or currencies.
- State store (BARC-022): `IStateStore` port and `InMemoryStateStore` in `Barc.Core.Persistence`; new assembly
  `Barc.Persistence.Sqlite` with WAL, STRICT tables, append-only task event rows, SHA-256-verified migrations,
  optimistic concurrency and user-only file permissions. New dependency: `Microsoft.Data.Sqlite`.
- Complete task aggregate (BARC-021): task origin, plan revisions, authorization records bound to plan revision
  and repository snapshot, numbered execution attempts, risk history, and event replay with corruption detection.
- Finding fingerprint algorithm v1 (BARC-020): `FindingFingerprinter`, `FingerprintInput` and `EvidenceKeys`
  (`code-v1`, `parts-v1`). Line-independent, hand-written canonical encoding, golden vectors produced by an
  independent implementation.
- `Barc.Core.Paths` (BARC-011): path pattern syntax v1 (`*`, `?`, whole-segment `**`, root-anchored, case-sensitive,
  printable ASCII) with a linear-time matcher and no regular expressions; `RepositoryPath`; `PathScope`;
  `WritablePathPolicy` with precedence protected > forbidden > allowed; a 64-row normative conformance corpus.
- .NET 11 solution `Barc.slnx` with `Barc.Core`, `Barc.Configuration` and `Barc.Cli`, shared build settings
  (nullable, warnings as errors, latest-recommended analyzers, code style enforced at build), central package
  management, committed lock files and nuget.org package source mapping.
- `Barc.Core` domain skeleton: risk, confidence and complexity levels; actors; the task lifecycle state machine
  with actor rules (only humans or policy authorize, policy never authorizes high/critical risk, only humans or
  external platform events complete); the engineering task aggregate with transition history; finding model,
  categories and fingerprint format; money with cost kinds (estimated, reported, billed); provider taxonomy enums.
- `Barc.Configuration`: loader and validator for `.barc/config.yaml` schema version 1 with a hostile-input YAML
  scanner, strict schema binding, semantic validation, safe defaults, stable `CFG` diagnostic codes with line and
  column, and "not implemented" warnings (`CFG0200`) for capabilities that have no effect yet.
- `barc` CLI: `--help`, `--version`, `--verbosity`, `barc version [--json]`, `barc config validate [--path] [--json]`
  with documented exit codes.
- JSON Schema `schemas/barc-config.v1.schema.json`, four example configurations and BARC's own
  `.barc/config.yaml`, all validated by tests against both the validator and the schema.
- xUnit v3 test suites for core, configuration and CLI on Microsoft.Testing.Platform, plus repository
  consistency tests that keep task files, `docs/roadmap/tasks.json`, the roadmap tables and documentation links in sync.
- Unhandled exceptions map to exit code `70`; JSON output uses minimal escaping and carries `schema_version`.
- CI workflow for Linux, Windows and macOS with SHA-pinned actions and locked restore; Dependabot configuration.
- Architecture documentation, 16 ADRs, threat model, roadmap with milestones M0–M12 and 114 task definitions.

### Changed

- Task authorizations and attempts accept only `snap1:` repository snapshot ids (also when replaying stored events).
- The hardened YAML reading pipeline is shared by configuration and policy (`StrictYaml`); source-level `CFG00xx`
  codes apply to every BARC YAML file.
- Task lifecycle: `Authorized → Planned` added (plan revised or risk raised invalidates the authorization).
  `EngineeringTask.TransitionTo` no longer enters `Authorized`, `Executing`, `Validating` or `Review`; use the
  dedicated operations. The constructor now requires a `TaskOrigin`. `EngineeringTask.EventCount` counts applied
  events; the persisted version (`1 + EventCount`) belongs to the state store.
- Configuration validation now compiles path patterns: character classes, braces, backslashes, `**` inside a
  segment, trailing `/` and non-ASCII characters are rejected with `CFG0106`. `working_directory` is validated as
  a literal repository path. The JSON Schema mirrors these rules.

### Fixed

- `CFG0107` diagnostics pointed at the wrong list index when earlier `paths.allowed` entries were invalid.

### Security

- Protected paths now include git control files at any depth: `**/.git/**` and `**/.gitattributes` (ADR-0017).
