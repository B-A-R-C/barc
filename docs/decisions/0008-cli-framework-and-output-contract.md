# ADR-0008: CLI framework and output contract

- Status: Accepted
- Date: 2026-11-30

## Context

The CLI is BARC's primary interface in CI and locally. Scripts will depend on its output and exit codes.

## Decision

1. Use **System.CommandLine** (Microsoft-maintained, stable) for parsing, help and completions.
2. **Standard output carries results only**; logs and human diagnostics go to standard error. Commands that
   produce data accept `--json` and emit a versioned JSON document (`schema_version` field, snake_case keys,
   source-generated serialization).
3. **Exit codes** are a stable contract: `0` success, `1` validation failed, `2` usage error, `3` input
   unavailable, `4` not supported in this version, `70` internal error. See `docs/reference/cli.md`.
4. Commands that are not implemented do not exist in the command tree; there are no placeholder commands that
   pretend to work.

## Consequences

- Output can be piped and parsed safely; CI can distinguish "invalid config" from "missing config".
- The JSON envelope is formalized for all commands in BARC-018.

## Alternatives considered

- **Spectre.Console.Cli:** rich output, but heavier and styling-oriented; may be added later for interactive
  rendering only if justified.
- **Hand-written parsing:** error-prone, no help/completion.
