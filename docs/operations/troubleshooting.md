# Troubleshooting

> **Status:** Covers BARC 0.1 (configuration validation and CLI). Every case below is reproducible today.

## Exit codes

| Code | Meaning | Typical cause |
|---|---|---|
| `0` | Success | Configuration valid (warnings may still be printed). |
| `1` | Validation failed | At least one `error` diagnostic. |
| `2` | Usage error | Unknown command or option, or no command given. Run `barc --help`. |
| `3` | Input unavailable | Configuration file missing or unreadable (`CFG0001`). |
| `4` | Not supported | Reserved; not emitted by any 0.1 command. |
| `70` | Internal error | An unexpected failure (bug) or cancellation; please report it with `barc version` output and a `--verbosity Debug` log. |

## "Configuration could not be read"

```text
/repo/.barc/config.yaml: error CFG0001: Configuration file '/repo/.barc/config.yaml' does not exist.
```

`barc config validate` looks for `.barc/config.yaml` relative to the **current directory**. Run it from the
repository root or pass `--path`. `CFG0001` is also reported for invalid UTF-8 (save the file as UTF-8) and for
permission problems.

## Common diagnostics and fixes

| Code | Example cause | Fix |
|---|---|---|
| `CFG0002` | File larger than 256 KiB | Configuration should be small; move bulk data out. |
| `CFG0003` | Unclosed bracket, bad indentation, tab indentation | Fix YAML syntax at the reported line/column. |
| `CFG0004` | `&defaults` / `*defaults` / `<<: *defaults` | Write values out explicitly; anchors and merge keys are not supported. |
| `CFG0005` | `!!int 1`, `!custom` | Remove the tag. |
| `CFG0006` | Deeply nested flow collections | Flatten the structure (max depth 16). |
| `CFG0007` | `Unknown key 'forbiden'` or `run: "make test"` | Check spelling against the [reference](configuration-reference.md); commands must be lists: `run: [make, test]`. Only the first such error is reported per run. |
| `CFG0008` | No `schema_version` | Add `schema_version: 1`. |
| `CFG0009` | `schema_version: 2` | Use a version listed by `barc version`. |
| `CFG0010` | A value looks like a token | Remove it and **revoke the credential**. Credentials never belong in this file. |
| `CFG0011` | Same key twice in one mapping | Remove the duplicate; YAML would otherwise silently keep only one. |
| `CFG0012` | Empty file, `---` separating documents, a list at the root | One mapping document with at least `schema_version: 1`. |
| `CFG0101` | `min_confidence: certain` | The message lists permitted values; values are case-sensitive kebab-case. |
| `CFG0102` | `backoff: 1h30m`, `timeout: 30` | One integer plus one unit: `90m`, `30s`. Max `366d`. |
| `CFG0104` | `per_task: 5` with `per_run: 2` | Narrower limits must not exceed broader ones. |
| `CFG0106` | `/src/**`, `../shared`, `src\\app` | Repository-relative, forward slashes, no `.`/`..` segments. |
| `CFG0107` | `allowed: [".github/**"]` | Protected paths can never be writable. Remove the pattern. |
| `CFG0109` | `required: [test]` without `commands.test` | Define the command or fix the name; providers referenced in `models` must exist and be enabled. |
| `CFG0112` | `pull_requests: true` without `execution: true` | Enable the prerequisite capability and its required settings. |
| `CFG0113` | `auto_authorize_max: high` | Maximum is `medium`; high-risk work always needs a human. |
| `CFG0200` (warning) | `execution: true` | Expected in 0.1: the capability is validated but not implemented. |

For machine processing use `--json` and read `diagnostics[].code`, `path`, `line` and `column`
([CLI reference](../reference/cli.md)).

## Build and SDK problems

See [getting started → common build problems](../development/getting-started.md#common-build-problems). The most
frequent is a missing .NET 11 SDK:

```text
A compatible .NET SDK was not found. Requested SDK version: 11.0.100
```

Install the .NET 11 SDK; `global.json` allows any later 11.0 feature band but no previews.

## Getting more detail

Add `--verbosity Debug` to see log messages on standard error, e.g. which file path was resolved
([logging and diagnostics](logging-and-diagnostics.md)).
