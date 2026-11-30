---
id: BARC-005
title: "CLI skeleton: help, version and config validate"
milestone: M0
priority: high
status: done
dependencies: [BARC-004]
optional_dependencies: []
complexity: small
risk: low
---

# BARC-005: CLI skeleton: help, version and config validate

Milestone: [M0 — Project Foundation](../roadmap.md#m0)

## Problem statement

Users and CI need a stable entry point with predictable output and exit codes.

## Objective

Provide `barc --help`, `barc version [--json]` and `barc config validate [--path] [--json]`.

## Detailed implementation requirements

1. System.CommandLine command tree; `--verbosity` global option.
2. stdout for results, stderr for logs and diagnostics.
3. Exit codes 0/1/2/3/4/70 as documented.
4. JSON output with `schema_version`, snake_case, source-generated serialization.
5. No commands for unimplemented features.

## Relevant components

`src/Barc.Cli` — `BarcCli`, `Commands/`, `ExitCodes`, `CliJsonContext`.

## Proposed approach

Keep the command tree buildable in-process so tests run the real CLI with captured writers ([ADR-0008](../../decisions/0008-cli-framework-and-output-contract.md)).

## Expected artifacts

- `barc` executable
- `tests/Barc.Cli.Tests`

## Acceptance criteria

- [x] `barc --help` lists commands and states the bootstrap limitation.
- [x] `barc version --json` is valid JSON.
- [x] `config validate` returns 0/1/3 for valid/invalid/missing and reports `path:line:col`.
- [x] Unknown commands return exit code 2.

## Required tests

- `CliTests` (8 tests, passing).

## Security considerations

The validate command reads files only; it never executes anything from the configuration.

## Documentation updates

- `docs/reference/cli.md`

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
