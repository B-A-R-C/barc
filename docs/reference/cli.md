# CLI reference (`barc`)

> **Status:** Describes BARC 0.1.0-alpha exactly. Commands that are not listed here do not exist; planned
> commands are listed at the end. The output contract is defined by
> [ADR-0008](../decisions/0008-cli-framework-and-output-contract.md) and will be formalized for all commands in
> [BARC-018](../roadmap/tasks/BARC-018.md).

## Synopsis

```text
barc [command] [options]

Commands:
  version          Show the BARC version and runtime information.
  config validate  Validate a BARC configuration file.
  policy validate  Validate the central operator policy.

Global options:
  -v, --verbosity <Trace|Debug|Information|Warning|Error|Critical|None>   default: Warning
  --policy <path>  Central operator policy file (overrides BARC_POLICY_FILE; never searched for)
  -?, -h, --help
  --version        (root only) print the version string
```

## Conventions

- **Standard output** carries results only; **standard error** carries logs and human-readable diagnostics.
- `--json` writes a single JSON document to standard output. JSON uses `snake_case` keys and a top-level
  `schema_version` for the document format. Only characters JSON requires are escaped (output is meant for
  terminals and JSON parsers, never for embedding in HTML), so values such as `0.1.0-alpha.0+abc` stay readable.
- Option names are case-sensitive. Options may appear after the command they belong to.

## Exit codes

| Code | Name | Meaning |
|---|---|---|
| `0` | Success | The command completed successfully. |
| `1` | ValidationFailed | The command ran and found the input invalid. |
| `2` | UsageError | Malformed command line: unknown command/option, missing command. Errors and the hint `Run 'barc --help' for usage.` are written to standard error. |
| `3` | InputUnavailable | A required input could not be read. |
| `4` | NotSupported | Reserved: functionality not supported by this version. Not emitted in 0.1. |
| `70` | InternalError | Unexpected internal error (an unhandled exception or cancellation). The message on standard error asks you to report it. |

Exit code meanings are never changed once released.

## `barc --help`

Prints usage for the root command; `barc <command> --help` prints usage for a command. Exit code `0`.

## `barc --version`

Prints the informational version, e.g. `0.1.0-alpha.0+b98d9e07f562d0ed6f8e4ba31168a3e026b2ac2d` (the suffix after
`+` is the source revision when built from a git checkout). Exit code `0`.

## `barc version`

```text
barc version [--json]
```

Text output:

```text
barc 0.1.0-alpha.0+b98d9e07f562d0ed6f8e4ba31168a3e026b2ac2d
runtime: .NET 11.0.0 (ubuntu 24.04.5 lts x64)
supported configuration schema versions: 1
```

`--json` output:

```json
{
  "schema_version": 1,
  "version": "0.1.0-alpha.0+b98d9e07f562d0ed6f8e4ba31168a3e026b2ac2d",
  "runtime": ".NET 11.0.0",
  "platform": "ubuntu 24.04.5 lts x64",
  "supported_schema_versions": [1]
}
```

| Field | Type | Description |
|---|---|---|
| `schema_version` | integer | Version of this output format (currently `1`). |
| `version` | string | Semantic version with optional build metadata. |
| `runtime` | string | .NET runtime description. |
| `platform` | string | Lower-cased OS description and process architecture. |
| `supported_schema_versions` | array of integers | Configuration `schema_version` values this build accepts. |

Exit code `0`.

## `barc config validate`

```text
barc config validate [--path|-p <file>] [--json]
```

Validates a repository configuration file ([configuration reference](../operations/configuration-reference.md)).
Never executes anything and never accesses the network.

| Option | Description |
|---|---|
| `-p`, `--path <file>` | File to validate, relative to the current directory or absolute. Default: `.barc/config.yaml`. |
| `--json` | Write a machine-readable report to standard output. |

Exit codes: `0` valid (warnings allowed), `1` invalid, `3` file missing or unreadable.

Text output: each diagnostic on standard error as
`<absolute path>[:<line>:<column>]: <severity> <code>[ [<node path>]]: <message>`, followed by one summary line on
standard output:

```text
/repo/custom.yaml:3:13: error CFG0107 [paths.allowed[0]]: '.github/**' targets a protected path. BARC never modifies .barc/**, .github/**, **/.git/**, .gitmodules, **/.gitattributes.
Configuration is invalid: /repo/custom.yaml
```

Summary lines: `Configuration is valid (schema version N): <path>`, `Configuration is invalid: <path>`, or
`Configuration could not be read: <path>`.

`--json` output (the diagnostics are not also written to standard error):

```json
{
  "schema_version": 1,
  "path": "/repo/bad.yaml",
  "valid": false,
  "configuration_schema_version": null,
  "diagnostics": [
    {
      "code": "CFG0102",
      "severity": "error",
      "message": "'soon' is not a valid duration. Use a positive integer followed by s, m, h or d (e.g. '30m'), at most 366d.",
      "path": "retry.backoff",
      "line": 2,
      "column": 10
    }
  ]
}
```

| Field | Type | Description |
|---|---|---|
| `schema_version` | integer | Version of this report format (currently `1`), independent of the configuration schema. |
| `path` | string | Absolute path of the validated file. |
| `valid` | boolean | `true` if there are no error diagnostics. |
| `configuration_schema_version` | integer or null | The file's `schema_version` if valid, otherwise `null`. |
| `diagnostics[].code` | string | Stable code, see the [code table](../operations/configuration-reference.md#diagnostic-codes). |
| `diagnostics[].severity` | `info` \| `warning` \| `error` | |
| `diagnostics[].message` | string | Human-readable; wording may change between releases — match on `code`. |
| `diagnostics[].path` | string or null | Dotted node path, e.g. `budget.limits.per_task`, `commands.build.run`. |
| `diagnostics[].line`, `column` | integer or null | 1-based source position when known. |

All fields are always present (`null` when not applicable).

## `barc policy validate`

```text
barc [--policy <path>] policy validate [--path|-p <file>] [--repository <dir>] [--json]
```

Validates the central operator policy ([configuration reference](../operations/configuration-reference.md#central-policy-file)).
The file is taken from `--path`, else the global `--policy`, else the `BARC_POLICY_FILE` environment variable. BARC
never searches for a policy file. If none is given, the command reports that the built-in conservative policy
applies and exits `0`. `--repository` names the repository the policy will be used with; a policy file inside it is
rejected (`POL0001`).

| Exit code | Meaning |
|---|---|
| `0` | Valid, or no policy given (built-in policy applies) |
| `1` | Invalid (diagnostics on standard error) |
| `3` | The given file cannot be read |

Text output (standard output): `Policy is valid (sha256:…): /path/to/barc-policy.yaml`. The hash is the policy's
content hash; comments and formatting do not change it.

`--json` output:

```json
{
  "schema_version": 1,
  "source": "command-line",
  "path": "/etc/barc/barc-policy.yaml",
  "valid": true,
  "content_hash": "sha256:…",
  "diagnostics": []
}
```

`source` is `built-in`, `command-line` or `environment`. `path` and `content_hash` are `null` when not applicable.
Diagnostics have the same shape as for `config validate`.

## Planned commands

None of these exist yet; they are listed so that scripts are not written against guessed names.

| Command | Purpose | Task |
|---|---|---|
| `barc config explain` | Effective policy with provenance | [BARC-015](../roadmap/tasks/BARC-015.md) |
| `barc config migrate` | Schema version migration (dry run by default) | [BARC-016](../roadmap/tasks/BARC-016.md) |
| `barc config init` | Commented starter configuration | [BARC-017](../roadmap/tasks/BARC-017.md) |
| `barc state …` | Read-only inspection of tasks, findings and history | [BARC-029](../roadmap/tasks/BARC-029.md) |
| `barc analyze` | Deterministic local analysis | [BARC-040](../roadmap/tasks/BARC-040.md) |
| `barc budget status` | Budget usage by scope and cost kind | [BARC-047](../roadmap/tasks/BARC-047.md) |
| `barc discover`, `barc plan` | AI-assisted discovery and planning (dry run) | [BARC-069](../roadmap/tasks/BARC-069.md) |
| `barc execute` | Run an authorized plan locally and emit a patch | [BARC-080](../roadmap/tasks/BARC-080.md) |
