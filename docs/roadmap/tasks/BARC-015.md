---
id: BARC-015
title: "barc config explain: effective policy with provenance"
milestone: M1
priority: medium
status: planned
dependencies: [BARC-014]
optional_dependencies: [BARC-018]
complexity: small
risk: low
---

# BARC-015: barc config explain: effective policy with provenance

Milestone: [M1 — Configuration, Policy and CLI](../roadmap.md#m1)

## Problem statement

Operators and maintainers cannot predict what BARC will do when three policy layers interact. Debugging "why did
BARC refuse to use the network for `install`?" requires seeing the effective policy and which layer decided.

## Objective

Add `barc config explain`, a read-only command that prints the effective policy with provenance.

## Detailed implementation requirements

1. Command: `barc config explain [--path <config>] [--policy <file>] [--json] [--key <dotted.path>]`.
2. Loads repository configuration and central policy (or built-in default), runs
   [BARC-014](BARC-014.md)'s resolver, prints every effective value with layer and source key path.
3. `--key` filters to one dimension (e.g. `budget.limits.monthly`, `paths.writable`).
4. Human output: aligned table `key | effective value | decided by | requested by repository`.
5. JSON output follows the CLI envelope from [BARC-018](BARC-018.md) if available, otherwise a versioned
   document with `schema_version: 1`.
6. Exit codes: `0` when resolution succeeds (warnings allowed), `1` on validation errors, `3` when inputs are
   unreadable.
7. Never prints credential values; credential references print as `env:NAME (set|unset)` without the value.

## Relevant components

- `Barc.Cli.Commands.ConfigCommand` (new subcommand), `Barc.Configuration.Policy`.

## Proposed approach

Implement a renderer over `EffectivePolicy` that walks dimensions in a fixed order so output is stable and
diff-friendly.

## Expected artifacts

- `src/Barc.Cli/Commands/ConfigExplainCommand.cs` (or method in `ConfigCommand`), JSON DTOs in `CliJsonContext`.

## Acceptance criteria

- [ ] Output for `examples/dotnet-library` with `examples/policy` matches a committed golden file.
- [ ] `--key` filtering works for every top-level dimension.
- [ ] No environment variable values appear in output (test sets a variable and asserts absence).
- [ ] Output order is deterministic across runs and platforms.

## Required tests

- Golden-file CLI tests (human and JSON).
- Credential redaction test.
- Unknown `--key` → usage error (exit 2).

## Security considerations

Read-only; must not resolve credentials beyond checking presence. Output may be pasted into issues, so it must be
safe to share.

## Documentation updates

- `docs/reference/cli.md` — `barc config explain`.
- `docs/operations/troubleshooting.md` — "Why was something refused?" using `config explain`.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-014](BARC-014.md) — Effective policy computation: restrictive merge of central policy and repository configuration
- **Optional** (useful, not required):
  - [BARC-018](BARC-018.md) — CLI output contract: JSON envelope, exit codes and terminal handling

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
