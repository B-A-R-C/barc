---
id: BARC-017
title: "barc config init: commented starter configuration"
milestone: M1
priority: low
status: planned
dependencies: [BARC-004]
optional_dependencies: [BARC-033]
complexity: small
risk: low
---

# BARC-017: barc config init: commented starter configuration

Milestone: [M1 — Configuration, Policy and CLI](../roadmap.md#m1)

## Problem statement

New users must write `.barc/config.yaml` from documentation. A generated, commented starter file with safe
defaults lowers the barrier and avoids copy-paste errors.

## Objective

Add `barc config init` that writes a commented, valid, conservative configuration.

## Detailed implementation requirements

1. `barc config init [--path .barc/config.yaml] [--profile minimal|discovery-only] [--force] [--stdout]`.
2. Refuses to overwrite an existing file unless `--force`; `--stdout` prints instead of writing.
3. Generated content: `schema_version: 1`, capabilities with execution/pull_requests **disabled**, commented-out
   examples for every section with a link to the configuration reference, no providers enabled.
4. If [BARC-033](BARC-033.md) is available, pre-fill commented `commands` suggestions for detected build systems
   (e.g. `dotnet`, `npm`), clearly marked "review before enabling". Without it, emit generic commented examples.
5. The generated file must pass `barc config validate` (enforced by a test for each profile).
6. Templates are embedded resources, not string concatenation spread through code.

## Relevant components

- `Barc.Cli.Commands.ConfigCommand` (`init` subcommand); templates in `src/Barc.Cli/Templates/`.

## Proposed approach

Use embedded `.yaml` templates with a minimal placeholder replacement for detected commands; no templating library.

## Expected artifacts

- Templates, subcommand, tests.

## Acceptance criteria

- [ ] Each profile generates a file that validates with zero errors and zero warnings.
- [ ] Existing files are never overwritten without `--force` (exit 1 with a clear message).
- [ ] Generated file enables nothing that can modify the repository or spend money.
- [ ] Writes create `.barc/` if missing and use LF line endings.

## Required tests

- Per-profile validation test; overwrite protection; `--stdout` output equality with written file.

## Security considerations

Never infer or write credentials. Detected commands are suggestions only and stay commented out, because running
repository-defined commands is a privileged decision for maintainers.

## Documentation updates

- `docs/reference/cli.md`, `docs/development/getting-started.md` (quick start), `README.md` quick start.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-004](BARC-004.md) — Repository configuration schema v1, loader and validator
- **Optional** (useful, not required):
  - [BARC-033](BARC-033.md) — Language and build-system detection

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
