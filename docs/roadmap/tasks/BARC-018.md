---
id: BARC-018
title: "CLI output contract: JSON envelope, exit codes and terminal handling"
milestone: M1
priority: medium
status: planned
dependencies: [BARC-005]
optional_dependencies: []
complexity: small
risk: low
---

# BARC-018: CLI output contract: JSON envelope, exit codes and terminal handling

Milestone: [M1 — Configuration, Policy and CLI](../roadmap.md#m1)

## Problem statement

`barc version --json` and `barc config validate --json` each define their own JSON shape (`VersionInfo`,
`ValidationReport`). As commands multiply, inconsistent envelopes, exit codes and terminal behavior will break
scripts. ADR-0008 states the contract but it is not formalized or tested centrally.

## Objective

Formalize and enforce the CLI output contract for all current and future commands.

## Detailed implementation requirements

1. Define a common JSON envelope: `{ "schema_version": 1, "command": "config validate", "barc_version": "...",
   "ok": bool, "exit_code": int, "result": {...}, "diagnostics": [...] }`. Existing command payloads move under
   `result`; document the change in `CHANGELOG.md` (pre-1.0 breaking change).
2. Centralize exit codes in `ExitCodes` and map unhandled exceptions to `70` with a single-line stderr message and
   no stack trace unless `--verbosity debug`.
3. Terminal handling: respect `NO_COLOR` and `--no-color`; never emit ANSI codes when stdout/stderr is redirected;
   all human output UTF-8 with LF.
4. Add a contract test fixture that runs every command in the tree with `--json` (where supported) and validates
   output against `schemas/barc-cli-output.v1.schema.json`.
5. Ensure stdout contains only the result even at `--verbosity trace` (logs go to stderr) — tested.

## Relevant components

- `Barc.Cli` (`BarcCli`, `CliJsonContext`, commands), `schemas/`.

## Proposed approach

Introduce `CommandResult<T>` and a single `OutputWriter` responsible for JSON vs human rendering, used by every
command action.

## Expected artifacts

- `src/Barc.Cli/Output/*.cs`, `schemas/barc-cli-output.v1.schema.json`, contract tests.

## Acceptance criteria

- [ ] All `--json` outputs validate against the envelope schema.
- [ ] Unhandled exception path returns `70` and prints no stack trace at default verbosity.
- [ ] With `NO_COLOR=1` or redirected output, no ESC (0x1B) bytes are written.
- [ ] At `--verbosity trace`, stdout of `config validate --json` is still parseable JSON.

## Required tests

- Contract test iterating the command tree; exception mapping test with a test-only failing command;
  color suppression tests; verbosity/stdout purity test.

## Security considerations

Error messages must not include secrets or full environment dumps; exception messages from parsers may include
untrusted content, so bound their length.

## Documentation updates

- `docs/reference/cli.md` — envelope, exit codes, color handling.
- `CHANGELOG.md` — breaking change note for JSON shape.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-005](BARC-005.md) — CLI skeleton: help, version and config validate
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
