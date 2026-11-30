# Configuration reference (`.barc/config.yaml`, schema version 1)

> **Status:** Parsing and validation of every key below is **implemented** in 0.1 (`barc config validate`).
> The *behavior* the keys control (discovery, execution, providers, budgets, pull requests, review) is
> **planned**; enabling `execution`, `pull_requests` or an AI provider today produces a `CFG0200` warning
> because the setting has no effect yet. Central operator policy is planned
> ([BARC-014](../roadmap/tasks/BARC-014.md)).

Related: [configuration architecture](../architecture/configuration.md) ·
[ADR-0005](../decisions/0005-repository-configuration-format.md) ·
[ADR-0006](../decisions/0006-central-policy-precedence.md) ·
[JSON Schema](../../schemas/barc-config.v1.schema.json) · [examples](../../examples/README.md)

## Location and processing

BARC reads `.barc/config.yaml` relative to the working directory (override with `barc config validate --path`).
Loading is a fail-closed pipeline; the first failing stage stops processing:

| Stage | Rejects | Codes |
|---|---|---|
| 1. Read | Missing/unreadable file, more than 256 KiB (262 144 bytes), invalid UTF-8 (a UTF-8 BOM is tolerated) | `CFG0001`, `CFG0002` |
| 2. Structural scan | YAML syntax errors, anchors, aliases, merge keys (`<<`), explicit tags (`!!int`, `!custom`), duplicate keys, non-scalar keys, more than one document, non-mapping root, nesting deeper than 16, credential-like values | `CFG0003`–`CFG0006`, `CFG0010`–`CFG0012` |
| 3. Schema binding | Unknown keys, values of the wrong type (e.g. a string where a list is expected), empty document | `CFG0007`, `CFG0012` |
| 4. Semantic validation | Everything in the key tables below | `CFG0008`, `CFG0009`, `CFG01xx`, `CFG0200` |

Notes:

- Stage 3 stops at the **first** unknown key or type mismatch; fix it and re-run to see the next.
- Stage 4 reports **all** semantic problems at once. Each diagnostic carries the dotted node path
  (`budget.limits.per_task`, `paths.allowed[1]`) and, when the node exists in the file, its line and column.
  Diagnostics about keys that are absent (e.g. "execution requires `paths.allowed`") point at the nearest
  existing parent, or carry no location.
- A configuration with any **error** is not used. Warnings do not invalidate it.
- Keys are `snake_case`. Identifiers and enumerated values are lowercase `kebab-case` and case-sensitive.

## Value types

| Type | Format | Example |
|---|---|---|
| identifier | lowercase kebab-case, 1–64 characters: `^[a-z][a-z0-9]*(-[a-z0-9]+)*$` | `ci-failure`, `build` |
| duration | positive integer (≤ 9 digits) followed by exactly one unit `s`, `m`, `h` or `d`; at most `366d`. No compound (`1h30m`) or ISO 8601 forms | `45s`, `30m`, `2h`, `90d` |
| amount | non-negative decimal number in `budget.currency` | `2.50` |
| path pattern | repository-relative glob, see [Path patterns](#path-patterns) | `src/**` |
| risk | `low`, `medium`, `high`, `critical` | |

## Top level

| Key | Type | Required | Default |
|---|---|---|---|
| `schema_version` | integer | **yes** | — Missing: `CFG0008`. Any value other than `1`: `CFG0009`. |
| `repository` | mapping | no | see below |
| `capabilities` | mapping | no | see below |
| `discovery` | mapping | no | see below |
| `triggers` | mapping | no | see below |
| `providers` | list | no | `[]` |
| `models` | mapping | no | see below |
| `budget` | mapping | no | see below |
| `risk` | mapping | no | see below |
| `paths` | mapping | no | see below |
| `commands` | mapping of identifier → command | no | `{}` |
| `validation` | mapping | no | see below |
| `pull_requests` | mapping | no | see below |
| `review` | mapping | no | see below |
| `retry` | mapping | no | see below |
| `logging` | mapping | no | see below |

The minimal valid file is `schema_version: 1`.

## `repository`

| Key | Type | Default | Constraints |
|---|---|---|---|
| `name` | string | none | Informational only (e.g. `owner/name`). Not validated beyond the credential check. |
| `default_branch` | string | `main` | `^[A-Za-z0-9][A-Za-z0-9._/\-]{0,199}$` and no `..` (`CFG0110`). |
| `include` | list of path patterns | `["**"]` | Analysis scope. An omitted **or empty** list means `["**"]`. Invalid patterns: `CFG0106`. |
| `exclude` | list of path patterns | `[]` | Removed from analysis scope. `CFG0106`. |

## `capabilities`

Everything that can modify a repository is off by default.

| Key | Type | Default | Notes |
|---|---|---|---|
| `discovery` | boolean | `true` | Analysis and finding recording. (Discovery itself is planned — [M3](../roadmap/roadmap.md#m3), [M6](../roadmap/roadmap.md#m6).) |
| `execution` | boolean | `false` | Execution of authorized tasks in a sandbox. Requires non-empty `paths.allowed` and `validation.required` (`CFG0112`). Always emits `CFG0200` in 0.1. If enabled while `discovery` is `false` and no `triggers.events` exist: `CFG0112` **warning**. |
| `pull_requests` | boolean | `false` | Publishing validated changes as pull requests. Requires `execution: true` (`CFG0112`). Always emits `CFG0200` in 0.1. |

## `discovery`

| Key | Type | Default | Constraints |
|---|---|---|---|
| `categories` | list of identifiers | all well-known categories | Invalid identifier: `CFG0110`. Well-known: `technical-debt`, `duplication`, `testing`, `correctness`, `performance`, `architecture`, `maintainability`, `documentation`, `security`, `obsolescence`, `simplification`, `dependencies`. Other syntactically valid identifiers are accepted for analyzer extensions. |
| `max_findings_per_run` | integer | `25` | 1–500 (`CFG0103`). |
| `min_confidence` | `low` \| `medium` \| `high` | `medium` | `CFG0101`. |
| `rejection_cooldown` | duration | `90d` | How long a rejected finding fingerprint is suppressed. `CFG0102`. |

## `triggers`

Schedules themselves (cron) are defined by the hosting CI system, e.g. the workflow `schedule:`; this section
only states which kinds of runs the repository accepts.

| Key | Type | Default | Constraints |
|---|---|---|---|
| `manual` | boolean | `true` | |
| `schedule` | boolean | `false` | |
| `events` | list of `{event, action}` | `[]` | Both keys required (`CFG0100`). `event`: `ci-failure`, `dependency-update`, `security-advisory`, `issue-labeled`. `action`: `investigate`, `propose-fix`, `discover`. Invalid values: `CFG0101`. |

## `providers`

A list of AI providers the repository permits. Credentials are **never** configured here
([authentication and secrets](authentication-and-secrets.md)).

| Key | Type | Default | Constraints |
|---|---|---|---|
| `id` | identifier | **required** | Unique (`CFG0111`); invalid: `CFG0110`; missing: `CFG0100`. |
| `kind` | `direct-api` \| `agent-sdk` \| `coding-cli` \| `hosted-agent` | **required** (`CFG0100`) | Integration style, see [ADR-0007](../decisions/0007-provider-integration-taxonomy.md). `CFG0101`. |
| `billing` | `api-usage` \| `subscription` \| `enterprise-contract` \| `self-hosted` | **required** (`CFG0100`) | Never assumed from `kind`. `CFG0101`. |
| `enabled` | boolean | `true` | |

If any provider is enabled:

- `budget.limits.per_task` **and** `budget.limits.monthly` must be set (`CFG0100` at `budget.limits`);
- a `CFG0200` warning states that providers are validated but never called in this version.

## `models`

Repositories request capability **tiers**, not model names. The operator's central policy maps tiers to concrete
models (planned, [BARC-052](../roadmap/tasks/BARC-052.md)).

| Key | Type | Default |
|---|---|---|
| `default` | model selection | `{ tier: standard, reasoning_effort: medium }`, any enabled provider |
| `activities` | mapping of `discovery` \| `planning` \| `implementation` \| `review` → model selection | `{}`; unknown activity: `CFG0101` |

Model selection:

| Key | Type | Default | Constraints |
|---|---|---|---|
| `provider` | identifier | any enabled provider | Must name a provider in `providers` with `enabled: true` (`CFG0109`). |
| `tier` | `economy` \| `standard` \| `frontier` | `standard` | `CFG0101`. |
| `model` | string | none | Optional explicit model id; 1–128 characters, no whitespace (`CFG0110`). Still subject to central policy allowlists (planned). |
| `reasoning_effort` | `low` \| `medium` \| `high` | `medium` | `CFG0101`. Providers without an equivalent control will ignore it and report so (planned). |

## `budget`

Budgets are enforced fail-closed by the budget ledger and scope planner ([ADR-0011](../decisions/0011-fail-closed-budget-enforcement.md),
[budget architecture](../architecture/budget.md#scopes-and-periods)). Each limit combines with central policy by
**minimum**. A money limit that is set in **no** layer, neither here nor in central policy, is **zero**: no spending
is permitted in that scope. A token limit set nowhere means no token limit (money limits still apply).
Central policy may additionally set provider and organization-wide totals shared by all repositories
([central policy file](#central-policy-file)); repository configuration cannot set or change them, and every call
must fit them as well. `reserve_fraction` applies to those day and month totals too.

| Key | Type | Default | Constraints |
|---|---|---|---|
| `currency` | ISO 4217 code | `USD` | Three uppercase letters (`CFG0105`). Applies to all amounts. No currency conversion is ever performed. |
| `limits.per_task` | amount | unset | ≥ 0 (`CFG0103`). |
| `limits.per_run` | amount | unset | ≥ 0. |
| `limits.daily` | amount | unset | ≥ 0. UTC day `[00:00, 24:00)`, per repository. Proactive work may use `daily × (1 − reserve_fraction)`. |
| `limits.monthly` | amount | unset | ≥ 0. UTC calendar month, per repository. Proactive work may use `monthly × (1 − reserve_fraction)`. |
| `tokens.per_task` | integer | unset | > 0 (`CFG0103`). Input plus output tokens. |
| `tokens.per_run` | integer | unset | > 0. |
| `execution.task_timeout` | duration | `30m` | ≤ `24h` (`CFG0103`). |
| `execution.run_timeout` | duration | `2h` | |
| `execution.max_concurrent_tasks` | integer | `1` | 1–16 (`CFG0103`). |
| `reserve_fraction` | number | `0` | 0–0.9 (`CFG0103`). Share of each period's budget held back for reactive work. |

Consistency rules (`CFG0104`): every set narrower limit must not exceed any set broader limit in the order
`per_task ≤ per_run ≤ daily ≤ monthly`; `tokens.per_task ≤ tokens.per_run`; `task_timeout ≤ run_timeout`.

## `risk`

| Key | Type | Default | Constraints |
|---|---|---|---|
| `auto_authorize_max` | `none` \| `low` \| `medium` | `none` | Highest risk that policy may authorize without a human. `high` or `critical`: `CFG0113` (policy ceiling); other values: `CFG0101`. |
| `rules` | list of `{paths, minimum}` | `[]` | Raises the minimum risk of changes touching matching paths. `paths` non-empty and `minimum` required (`CFG0100`); `minimum` is a risk (`CFG0101`); patterns: `CFG0106`. |

High and critical risk tasks **always** require human authorization; this is a built-in invariant also enforced by
the task lifecycle in `Barc.Core`, not a configurable setting.

## `paths`

Write policy for the planned execution capability.

| Key | Type | Default | Constraints |
|---|---|---|---|
| `allowed` | list of path patterns | `[]` (nothing writable) | `CFG0106`; explicitly targeting a protected path: `CFG0107`. |
| `forbidden` | list of path patterns | `[]` | `CFG0106`. Takes precedence over `allowed`. |

### Protected paths

BARC never modifies these, regardless of configuration or policy (built-in invariant,
[ADR-0006](../decisions/0006-central-policy-precedence.md), [ADR-0017](../decisions/0017-protect-git-control-files-at-any-depth.md)):

```text
.barc/**   .github/**   **/.git/**   .gitmodules   **/.gitattributes
```

Write permission is decided with this precedence (implemented in `Barc.Core.Paths.WritablePathPolicy`; it will be
enforced on change sets by [BARC-075](../roadmap/tasks/BARC-075.md)):

1. a **protected** path is never writable;
2. otherwise a path matching any **`forbidden`** pattern is not writable;
3. otherwise a path is writable only if it matches an **`allowed`** pattern.

A pattern in `paths.allowed` that explicitly names a protected location is rejected with `CFG0107`, so that
configuration does not suggest a permission BARC will never grant. BARC judges this by the pattern's shortest
concrete match (`.github/*` → `.github/x`; `vendor/.git/**` → `vendor/.git`). Broad patterns such as `**`,
`src/**` or `*/.github/**` are accepted; protected paths are subtracted anyway.

### Path patterns

> **Status:** Implemented in 0.2 ([BARC-011](../roadmap/tasks/BARC-011.md)); syntax version 1. The normative
> examples are the conformance corpus [`glob-conformance.txt`](../../tests/Barc.Core.Tests/Paths/glob-conformance.txt),
> which the test suite runs on Linux, Windows and macOS.

Patterns are matched against repository-relative paths, segment by segment:

| Syntax | Meaning | Example | Matches | Does not match |
|---|---|---|---|---|
| literal | Exact, **case-sensitive** text of one segment | `src/app.cs` | `src/app.cs` | `Src/app.cs`, `src/app.cs.bak` |
| `*` | Zero or more characters within one segment | `src/*.cs` | `src/app.cs`, `src/.cs` | `src/lib/app.cs` |
| `?` | Exactly one character (Unicode scalar) within a segment | `file?.txt` | `file1.txt` | `file.txt`, `file12.txt` |
| `**` | A whole segment matching zero or more segments | `src/**` | `src`, `src/a/b.cs` | `srcx/a`, `lib/src/a` |
| no `/` | Matches **only at the repository root** (no implicit `**/`) | `*.lock` | `a.lock` | `src/a.lock` |

- Write `**/*.lock` to match at any depth and `dir/**` for a directory and everything below it.
- Dotfiles are not special: `*` matches `.env`, and `**` descends into `.config/`.
- Matching is ordinal and case-sensitive on every platform, because git paths are case-sensitive and policy must
  not depend on the machine evaluating it.
- Paths are compared exactly as git stores them, without Unicode normalization. To keep this unambiguous,
  patterns are restricted to **printable ASCII** (use `?` or `*` for other characters), and paths containing the
  only characters whose canonical form is ASCII (U+212A, U+037E, U+1FEF) are rejected.

Syntax errors (`CFG0106`, with a message naming the problem):

| Rejected | Reason |
|---|---|
| empty, longer than 512 characters | — |
| `[abc]`, `[!x]`, `{a,b}` | Character classes and braces are not supported in v1 (list separate patterns) |
| `a**b`, `src/**.cs` | `**` must be a whole segment |
| `dir/` | Trailing `/`; write `dir/**` |
| `\*`, `src\app` | Backslashes (escapes or Windows separators) |
| `/etc/**`, `C:/x` | Must be relative to the repository root |
| `a//b`, `./src`, `src/../x` | Empty, `.` or `..` segments |
| `café/**`, tabs, control or bidirectional-override characters | Only printable ASCII |

Matching runs in time linear in the path length (no regular expressions, no backtracking), so a pattern cannot
be used to slow BARC down.

## `commands`

A mapping from command name to definition. Commands run only inside the planned sandbox
([agent execution](../architecture/agent-execution.md)); BARC 0.1 never executes them.

| Key | Type | Default | Constraints |
|---|---|---|---|
| *(name)* | identifier | — | `CFG0110`. |
| `run` | list of strings | **required** | Executable followed by arguments. Must be non-empty, without empty items (`CFG0108`); arguments must not contain NUL, CR or LF (`CFG0108`). A plain string (shell form) is a type mismatch (`CFG0007`): shell strings are not supported. |
| `timeout` | duration | `15m` | ≤ `6h` (`CFG0103`). |
| `working_directory` | path | repository root | A literal repository-relative path (no pattern syntax): forward slashes, no leading or trailing `/`, no `.`/`..` segments, no control characters (`CFG0106`). |
| `network` | boolean | `false` | Requests network access; subject to central policy (planned). |

## `validation`

| Key | Type | Default | Constraints |
|---|---|---|---|
| `required` | list of command names | `[]` | Each must exist in `commands` (`CFG0109`). Required for `execution: true` (`CFG0112`). |
| `optional` | list of command names | `[]` | `CFG0109`. A command cannot be both required and optional (`CFG0111`). |

## `pull_requests`

BARC never merges ([ADR-0012](../decisions/0012-no-automatic-merge.md)); there is no auto-merge setting.

| Key | Type | Default | Constraints |
|---|---|---|---|
| `draft` | boolean | `true` | |
| `branch_prefix` | string | `barc/` | Valid branch-name characters and must end with `/` (`CFG0110`). |
| `labels` | list of strings | `["barc"]` | Each 1–50 characters (`CFG0110`). |
| `max_open` | integer | `3` | 1–20 (`CFG0103`). |

## `review`

| Key | Type | Default | Constraints |
|---|---|---|---|
| `required_approvals` | integer | `1` | 1–10 (`CFG0103`). |
| `integrations` | list of `github` \| `hairs` \| `webhook` | `[github]` | `CFG0101`. See [review systems](../integrations/review-systems.md). |

## `retry`

| Key | Type | Default | Constraints |
|---|---|---|---|
| `max_attempts` | integer | `2` | 1–5 (`CFG0103`). |
| `backoff` | duration | `10m` | |

## `logging`

| Key | Type | Default | Constraints |
|---|---|---|---|
| `level` | `trace` \| `debug` \| `information` \| `warning` \| `error` | `information` | `CFG0101`. Applies to planned runs; the CLI's own verbosity is set with `--verbosity`. |
| `retention` | duration | `30d` | Retention of run logs and reports by integrations that store them (planned). |

## Credential-like values

Any scalar **value** of at least 16 characters matching a well-known credential format is rejected with
`CFG0010` (keys are not checked). Recognized shapes: Anthropic (`sk-ant-…`), OpenAI (`sk-…`, `sk-proj-…`,
`sk-svcacct-…`), GitHub (`ghp_`, `gho_`, `ghu_`, `ghs_`, `ghr_`, `github_pat_`), AWS access key ids (`AKIA…`),
Google API keys (`AIza…`), Slack tokens (`xox?-…`) and PEM private key headers. The message never repeats the
value. This is a safety net, not a secret scanner. If a real credential was committed, **revoke it** — removing it
from the file does not remove it from git history.

## Diagnostic codes

| Code | Severity | Meaning |
|---|---|---|
| `CFG0001` | error | File does not exist, cannot be read, or is not valid UTF-8. |
| `CFG0002` | error | File exceeds 256 KiB. |
| `CFG0003` | error | Not well-formed YAML. |
| `CFG0004` | error | Anchors, aliases or merge keys used. |
| `CFG0005` | error | Explicit YAML tag used. |
| `CFG0006` | error | Nesting deeper than 16 levels. |
| `CFG0007` | error | Unknown key, wrong value type, or non-scalar mapping key. |
| `CFG0008` | error | `schema_version` missing. |
| `CFG0009` | error | `schema_version` not supported. |
| `CFG0010` | error | Value looks like a credential. |
| `CFG0011` | error | Duplicate key in a mapping. |
| `CFG0012` | error | Empty document, more than one document, or root is not a mapping. |
| `CFG0100` | error | Required value missing. |
| `CFG0101` | error | Value is not one of the permitted identifiers (message lists them). |
| `CFG0102` | error | Invalid duration. |
| `CFG0103` | error | Number out of range. |
| `CFG0104` | error | Inconsistent limits (budget nesting, tokens, timeouts). |
| `CFG0105` | error | Invalid currency code. |
| `CFG0106` | error | Invalid path pattern (see [Path patterns](#path-patterns)) or invalid working directory. |
| `CFG0107` | error | Protected path listed as writable. |
| `CFG0108` | error | Invalid command definition. |
| `CFG0109` | error | Reference to an undefined command or to an undefined/disabled provider. |
| `CFG0110` | error | Invalid identifier, branch name, model id or label. |
| `CFG0111` | error | Identifier defined twice (provider id; command both required and optional). |
| `CFG0112` | error or warning | Capability enabled without what it depends on. |
| `CFG0113` | error | Setting exceeds a limit repository configuration may never exceed (`auto_authorize_max` above `medium`). |
| `CFG0200` | warning | Capability enabled that this BARC version does not implement; it has no effect. |

Codes are stable: they are never reused or renumbered. New codes may be added in any release.

## Central policy file

> **Status:** Implemented ([BARC-013](../roadmap/tasks/BARC-013.md)): loading and validation (`barc policy validate`).
> Combining it with repository configuration is implemented as a library API ([BARC-014](../roadmap/tasks/BARC-014.md)).

The operator's policy is passed with `--policy <path>` or `BARC_POLICY_FILE` and is never read from the analyzed
repository. Without either, the built-in conservative policy applies. Example:
[`examples/policy/barc-policy.yaml`](../../examples/policy/barc-policy.yaml).

| Key | Type | Default | Constraints |
|---|---|---|---|
| `schema_version` | integer | **required** | `1` (`POL0100`). |
| `organization.id` | string | none | 1–100 of `A-Z a-z 0-9 . _ -` (`POL0103`). |
| `organization.budget.limits.{daily,monthly}` | number ≥ 0 | unset (no organization-wide total) | **Organization-wide totals** per UTC day / month, shared by every repository that uses the same ledger (`organization:<id>/…` scopes). Requires `organization.id` (`POL0101`); `daily` ≤ `monthly` (`POL0108`). Every `budget.limits`, `providers[].budget.limits` and `repositories[].budget.limits` daily/monthly value must not exceed the total for the same period (`POL0112`). |
| `autonomy.max_auto_authorize` | `none`/`low`/`medium` | `none` | `high`/`critical` rejected (`POL0110`). |
| `autonomy.allow_execution`, `autonomy.allow_pull_requests` | boolean | `false` | Organization ceilings. |
| `providers[].id` | identifier | **required** | Unique (`POL0104`, `POL0103`). |
| `providers[].kind`, `providers[].billing` | enum | **required** | As in repository configuration (`POL0101`, `POL0102`). |
| `providers[].credential.env` | string | none | Environment variable **name** matching `[A-Z_][A-Z0-9_]*` (`POL0105`). No other credential form exists. |
| `providers[].models[].id` | string | **required** | Opaque vendor id, 1–128 characters, no whitespace, unique per provider (`POL0103`, `POL0104`). |
| `providers[].models[].tiers` | list of `economy`/`standard`/`frontier` | **required**, ≥ 1 | Unknown tiers rejected (`POL0102`). |
| `providers[].budget.limits.{daily,monthly}` | number ≥ 0 | unset (no provider total) | **Provider totals** per UTC day / month across all repositories that share a ledger (`provider:<id>/…` scopes); only calls to that provider count. `daily` ≤ `monthly` (`POL0108`); within organization totals (`POL0112`). |
| `price_table` | path | none | Resolved relative to the policy file (`POL0111`); see [Price table](#price-table). |
| `budget.currency` | ISO 4217 | `USD` | Currency of **every** limit in the file, including provider and organization totals (`POL0108`). |
| `budget.limits.{per_task,per_run,daily,monthly}` | number ≥ 0 | unset (no central cap) | Caps for **each repository on its own**, combined with repository configuration by minimum; not shared totals. Must nest (`POL0108`); within organization totals (`POL0112`). |
| `network.allowed_hosts` | list of host names | `[]` | Exact lowercase DNS names; no scheme, port, path or wildcard (`POL0106`). |
| `repositories[].match` | path pattern over `owner/name` | **required** | [Path pattern](#path-patterns) syntax (`POL0109`). |
| `repositories[].budget.limits` | limits | none | May only lower the central `budget.limits` caps (`POL0107`); within organization totals (`POL0112`). Overrides cannot change provider or organization totals, which other repositories share. |
| `repositories[].autonomy` | autonomy | none | May only narrow (`POL0107`). |

| Code | Meaning |
|---|---|
| `POL0001` | Policy file is inside the analyzed repository (symbolic links resolved). |
| `POL0100` | `schema_version` missing or unsupported. |
| `POL0101` | Required value missing (including `organization.id` when `organization.budget` is set). |
| `POL0102` | Value is not one of the permitted identifiers (including unknown tiers). |
| `POL0103` | Malformed identifier (organization, provider, model). |
| `POL0104` | Duplicate identifier or host. |
| `POL0105` | Credential reference is not an environment variable name. |
| `POL0106` | Invalid network host. |
| `POL0107` | Repository override would widen the organization policy. |
| `POL0108` | Invalid currency, negative or inconsistent budget limits. |
| `POL0109` | Invalid repository pattern. |
| `POL0110` | Automatic authorization above `medium`. |
| `POL0111` | Invalid file reference. |
| `POL0112` | A central, provider or override day/month limit exceeds the organization-wide total for the same period. |

Combining with repository configuration ([BARC-014](../roadmap/tasks/BARC-014.md)) narrows requests with warnings, and only
currency mismatches are errors:

| Code | Severity | Meaning |
|---|---|---|
| `POL1001` | warning | Provider (or a model selection's provider) not allowed by central policy; not used. |
| `POL1002` | warning | Provider declared with a different kind or billing than central policy; not used. |
| `POL1003` | warning | Explicit model not in the central allowlist; the tier is used instead. |
| `POL1004` | warning | Execution or pull requests requested but not allowed. |
| `POL1005` | warning | Automatic authorization lowered. |
| `POL1006` | warning | A budget limit lowered by central policy or an override. |
| `POL1007` | warning | A command requests network, but central policy allows no hosts. |
| `POL1100` | error | Repository and central budgets use different currencies. |

The effective policy is built-in invariants ∩ central policy ∩ repository configuration. The normative per-key rules
are in [configuration architecture](../architecture/configuration.md#1-three-layers-each-can-only-restrict).
`barc config explain` ([BARC-015](../roadmap/tasks/BARC-015.md)) will show each effective value and the layer that
determined it. Configuration will be read from the default branch at the analyzed commit, never from a pull request
branch ([ADR-0006](../decisions/0006-central-policy-precedence.md)).

## Price table

> **Status:** Implemented ([BARC-042](../roadmap/tasks/BARC-042.md)). Example (fictitious values):
> [`examples/policy/prices.yaml`](../../examples/policy/prices.yaml).

| Key | Type | Constraints |
|---|---|---|
| `schema_version` | integer | `1` (`PRC0100`). |
| `version` | string | **Required**, 1–100 characters; recorded on every estimate (`PRC0103`). |
| `currency` | ISO 4217 | **Required**; one currency per table, and entries cannot set their own (`PRC0107`). |
| `prices[].provider` | identifier | **Required** (`PRC0103`). |
| `prices[].model` | string | **Required**; opaque vendor id, 1–128 characters, no whitespace (`PRC0103`). |
| `prices[].billing` | enum | **Required**: `api-usage`, `subscription`, `enterprise-contract`, `self-hosted` (`PRC0101`, `PRC0102`). |
| `prices[].effective_from` | timestamp | **Required**, with an explicit offset, e.g. `2026-12-01T00:00:00Z` (`PRC0105`). |
| `prices[].effective_until` | timestamp or `null` | Exclusive end; must be later than `effective_from`; `null` means open-ended (`PRC0105`). |
| `prices[].per_million_tokens.{input,output}` | number ≥ 0 | **Required** (`PRC0101`, `PRC0104`). |
| `prices[].per_million_tokens.{cached_input,cache_write,reasoning}` | number ≥ 0 | Optional. Usage in an unpriced dimension makes estimates unknown, never zero. |
| `prices[].per_request` | number ≥ 0 | Optional; default `0`. |

Intervals for the same provider, model and billing model must not overlap (`PRC0106`). A price table inside the
analyzed repository is rejected (`PRC0001`). Maximum size: 1 MiB.

## Evolution

Within schema version 1 only backward-compatible additions are made (new optional keys with safe defaults).
`organization.budget` and `providers[].budget` in the central policy are such additions: they are optional, unset
means "no shared total" (exactly the behavior before they existed), and policies that do not use them keep the
same content hash. They therefore did **not** bump the policy `schema_version`. An older BARC rejects a policy that
uses them (unknown key), which fails closed.
Because unknown keys are errors, a file using a key introduced in a newer BARC fails on an older BARC with
`CFG0007` instead of being misread. Incompatible changes require `schema_version: 2` and a migration path
([BARC-016](../roadmap/tasks/BARC-016.md), [release and versioning](../governance/release-and-versioning.md)).
