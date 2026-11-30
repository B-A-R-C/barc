---
id: BARC-012
title: "Explicit task definition files (.barc/tasks/*.yaml): schema and validation"
milestone: M1
priority: high
status: planned
dependencies: [BARC-004, BARC-011]
optional_dependencies: []
complexity: medium
risk: low
---

# BARC-012: Explicit task definition files (.barc/tasks/*.yaml): schema and validation

Milestone: [M1 — Configuration, Policy and CLI](../roadmap.md#m1)

## Problem statement

Maintainers need to request specific maintenance work ("upgrade the test framework", "add XML docs to the public
API of Foo") without relying on discovery. ADR-0005 reserves `.barc/tasks/*.yaml` for this, but there is no
schema, loader or validation.

## Objective

Define schema version 1 for explicit task definition files and validate them with the same fail-closed pipeline
as `.barc/config.yaml`.

## Detailed implementation requirements

1. File location: `.barc/tasks/<id>.yaml`; the file name (without extension) must equal the task's `id`
   (kebab-case identifier, ≤ 64 chars). Other extensions in the directory are ignored with an info diagnostic.
2. Schema (all keys snake_case, unknown keys are errors):
   ```yaml
   schema_version: 1
   id: upgrade-xunit
   title: Upgrade tests to the current xUnit major version
   description: |            # free text; treated as untrusted data in prompts
     ...
   category: maintainability  # FindingCategory
   scope:
     paths: ["tests/**"]      # must be a subset of paths.allowed (checked by effective policy, BARC-014)
   risk: medium               # requested minimum; classifier may only raise it
   acceptance:                # human-readable criteria, required, 1..20 items
     - All test projects build and pass
   validation:
     required: [build, test]  # names from config `commands`
   schedule: once | recurring
   enabled: true
   ```
3. Reuse `YamlSecurityScanner` and the size limit (256 KiB per file); cap the directory at 200 task files and
   2 MiB total to bound work.
4. Validation errors are reported per file with path and location; one invalid task file does not invalidate
   the repository configuration, but the task is never loaded.
5. Cross-file rules: unique ids; `validation.required` references must exist in the loaded configuration.
6. Expose `TaskDefinitionLoader.LoadDirectoryAsync(repoRoot, BarcConfiguration)` returning definitions plus
   diagnostics. `barc config validate` validates task files too and prints them grouped by file.
7. Add `schemas/barc-task.v1.schema.json` and examples under `examples/dotnet-library/.barc/tasks/`.

## Relevant components

- `Barc.Configuration` — new `Tasks/` namespace (`TaskDefinition`, `TaskDefinitionLoader`, raw DTOs).
- `Barc.Cli.Commands.ConfigCommand` — include task files in validation output (JSON report gains `files[]`).
- `Barc.Core.Paths` from [BARC-011](BARC-011.md) for scope pattern validation.

## Proposed approach

Factor the scanner + strict deserializer into a reusable `StrictYamlReader<TRaw>` used by both loaders, then add a
`TaskDefinitionValidator` mirroring `ConfigurationValidator`. Use new diagnostic codes in a `CFG03xx` range for
task-file-specific rules (e.g. `CFG0300` id/file name mismatch).

## Expected artifacts

- `src/Barc.Configuration/Tasks/*.cs`, `src/Barc.Configuration/Yaml/StrictYamlReader.cs`
- `schemas/barc-task.v1.schema.json`, example task files
- Updated `DiagnosticCodes` with documented new codes

## Acceptance criteria

- [ ] A valid example task file loads into an immutable `TaskDefinition` with defaults applied.
- [ ] Id/file name mismatch, duplicate ids, unknown command references and unknown keys each produce a distinct
      stable diagnostic code with file and line.
- [ ] Hostile YAML defenses (anchors, tags, duplicates, depth) apply to task files (shared tests).
- [ ] `barc config validate` exits `1` when any task file is invalid and lists all of them.
- [ ] Example task files pass both the validator and the JSON Schema (extend `ExampleConfigurationTests`).
- [ ] Loading never executes anything and never reads files outside `.barc/tasks/`.

## Required tests

- Loader tests for each rule above; directory limits (201 files, oversized total) rejected.
- Symlinked task file pointing outside the repository is rejected (do not follow symlinks).
- CLI test for grouped human output and JSON `files[]` output.

## Security considerations

Task descriptions are attacker-controllable text that later reaches prompts: they must be stored as data and
tagged as untrusted ([BARC-057](BARC-057.md)). A task definition is a *request*, never an authorization; it enters
the lifecycle at `Discovered` like any finding-derived task.

## Documentation updates

- `docs/operations/configuration-reference.md` — new "Task definition files" section and codes.
- `docs/architecture/configuration.md` — task files in the configuration model.
- `examples/README.md` — list the task examples.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-004](BARC-004.md) — Repository configuration schema v1, loader and validator
  - [BARC-011](BARC-011.md) — Glob path matcher with specified, tested semantics
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
