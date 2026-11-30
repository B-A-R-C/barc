---
id: BARC-016
title: "Configuration schema evolution: version negotiation and migration framework"
milestone: M1
priority: medium
status: planned
dependencies: [BARC-004]
optional_dependencies: []
complexity: medium
risk: medium
---

# BARC-016: Configuration schema evolution: version negotiation and migration framework

Milestone: [M1 — Configuration, Policy and CLI](../roadmap.md#m1)

## Problem statement

`schema_version` is required and only version 1 is supported (`ConfigurationValidator.SupportedSchemaVersions`).
ADR-0005 promises that BARC supports the current and previous schema version and provides a migration path, but no
mechanism exists for reading older versions or upgrading files.

## Objective

Create the framework for schema version negotiation and deterministic, reviewable migrations, before a second
schema version exists.

## Detailed implementation requirements

1. Introduce `IConfigurationMigration { int From; int To; MigrationResult Apply(YamlMappingNode) }` operating on
   the YAML representation model so comments outside changed nodes can be preserved where YamlDotNet allows
   (document limitations).
2. Loader behavior: if `schema_version` is supported directly → load; if it is older and a migration chain exists
   to the current version → migrate in memory, load, and emit warning `CFG0014` ("deprecated schema version");
   if newer than supported → existing `CFG0009` with "upgrade BARC" guidance.
3. `barc config migrate [--path] [--to N] [--write]`: without `--write` prints a unified diff of the migrated file
   to stdout; with `--write` replaces the file atomically (write temp + rename). Exit `0` when no migration needed
   or written, `1` on failure.
4. Migrations must be pure and idempotent; a migration test harness verifies `Apply(Apply(x)) == Apply(x)` for
   each sample.
5. Policy for removing support: a schema version may be dropped only in a BARC minor release ≥ 6 months after its
   successor shipped, announced in `CHANGELOG.md` (record this in governance docs).
6. Ship a **test-only** synthetic migration (v0 → v1, registered only in tests) to exercise the framework without
   inventing a real v2.

## Relevant components

- `Barc.Configuration` — `Migrations/` namespace; `ConfigurationLoader` negotiation.
- `Barc.Cli` — `config migrate` subcommand.

## Proposed approach

Keep migrations as a registry keyed by `From`; build chains by walking `From → To`. Diff output uses a small
internal line-diff (Myers) to avoid a dependency.

## Expected artifacts

- `src/Barc.Configuration/Migrations/*.cs`, CLI subcommand, tests with synthetic migration.

## Acceptance criteria

- [ ] With the synthetic migration registered, a v0 document loads with `CFG0014` and is valid.
- [ ] `config migrate` without `--write` never modifies the file (checked via file hash).
- [ ] `--write` is atomic: an injected failure leaves the original file intact.
- [ ] Migrations are idempotent for all samples.
- [ ] Newer-than-supported versions still fail with `CFG0009`.

## Required tests

- Chain resolution (missing link → error), idempotency harness, atomic write failure injection, CLI diff output.

## Security considerations

Migration operates on untrusted content; it reuses the security scanner before migrating. `--write` must refuse
symlinks and paths outside the working directory's repository.

## Documentation updates

- `docs/governance/release-and-versioning.md` — schema support window.
- `docs/operations/configuration-reference.md` — versioning section.
- `docs/reference/cli.md` — `barc config migrate`.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-004](BARC-004.md) — Repository configuration schema v1, loader and validator
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
