# Configuration and policy architecture

> **Status:** Implemented: repository configuration schema v1 with hostile-input defenses and semantic validation
> (`barc config validate`, 0.1); path matching semantics ([BARC-011](../roadmap/tasks/BARC-011.md)); the central
> operator policy file (`barc policy validate`, [BARC-013](../roadmap/tasks/BARC-013.md)); effective policy computation
> with provenance ([BARC-014](../roadmap/tasks/BARC-014.md); library API, shown by `barc config explain` once
> [BARC-015](../roadmap/tasks/BARC-015.md) lands). Planned: task definition files
> ([BARC-012](../roadmap/tasks/BARC-012.md)) and schema migration ([BARC-016](../roadmap/tasks/BARC-016.md)).

The per-key reference is [operations/configuration-reference.md](../operations/configuration-reference.md).
This page explains the design. Decisions: [ADR-0005](../decisions/0005-repository-configuration-format.md),
[ADR-0006](../decisions/0006-central-policy-precedence.md).

## 1. Three layers, each can only restrict

```mermaid
flowchart LR
  B["Built-in invariants<br/>(compiled into BARC)"] --> I1(("∩"))
  P["Central operator policy<br/>(outside the repository)"] --> I1
  I1 --> I2(("∩"))
  R["Repository configuration<br/>.barc/config.yaml @ default branch"] --> I2
  I2 --> E["Effective policy<br/>(what BARC enforces)"]
```

| Layer | Who controls it | Examples | Trust |
|---|---|---|---|
| Built-in invariants | BARC maintainers, via code review and ADRs | Protected paths; high/critical risk needs a human; no auto-merge; unknown cost ⇒ no spend; agents never authorize | Trusted |
| Central policy | Operator of the BARC installation | Allowed providers and models, tier→model mapping, price table, organization budgets, network allowlist, maximum autonomy | Trusted |
| Repository configuration | Anyone who can change the default branch | Capabilities, budgets, writable paths, commands, risk rules, review requirements | **Untrusted** |

Combination rules are implemented by `EffectivePolicyResolver` ([BARC-014](../roadmap/tasks/BARC-014.md)). It is a
pure function of the built-in invariants, the central policy, the repository configuration and the **repository
identity** (`owner/name`). The identity is established by the controller, never taken from `repository.name` in the
untrusted configuration, so a repository cannot claim another name to escape an override. Central per-repository
overrides whose `match` covers the identity form an extra narrowing layer.

| Dimension | Rule | Layers today |
|---|---|---|
| `execution`, `pull_requests` | AND (pull requests also need effective execution) | central `autonomy.allow_*`, overrides, repository `capabilities.*` |
| Automatic authorization | Minimum; `none` is lowest | built-in ceiling `medium`, central, overrides, repository `risk.auto_authorize_max` |
| Money limits (`per_task`, `per_run`, `daily`, `monthly`) | Minimum of the layers that set one; **unset everywhere ⇒ 0 (no spend)** | central, overrides, repository |
| Budget currency | Central currency; a repository that sets limits in another currency is an **error** (`POL1100`) | central, repository |
| Providers | Intersection; central definition (kind, billing, credential, models) wins; a repository describing a provider differently cannot use it | central, repository (enabled only) |
| Explicit model ids | Must be in the central allowlist of the selected (or any usable) provider; otherwise dropped, tier kept | central, repository |
| Command network | AND of the command's request and "central policy allows at least one host" | central `network.allowed_hosts`, repository |
| Writable paths | protected > forbidden > allowed | built-in protected paths, repository `paths.*` |
| Required approvals | Maximum | built-in minimum 1, repository |
| Risk rules | Union (rules only raise risk) | repository |
| Automatic merge | Always false | built-in |
| Tokens, timeouts, concurrency, reserve fraction, discovery and pull request settings | Repository value (no central key in schema v1; future keys combine by minimum) | repository |

Every effective value carries its **provenance**, `Layer:path` (for example `Central:budget.limits.monthly`). On ties
the most authoritative layer is named. A request the central policy narrows yields a `POL1xxx` warning rather than an
error, so repositories stay portable between installations. Only inconsistencies that cannot be narrowed safely
(currency mismatch) are errors and prevent a run. A golden test pins the effective policy of
`examples/dotnet-library` under `examples/policy`, and a property test checks 1,000 random layer combinations for
monotonic narrowing.

Already enforced without central policy: repository configuration cannot list a protected path as writable
(`CFG0107`) and cannot permit automatic authorization above `medium` (`CFG0113`).

**Write permission precedence** (implemented as `Barc.Core.Paths.WritablePathPolicy`, [BARC-011](../roadmap/tasks/BARC-011.md)):
protected paths > `forbidden` > `allowed`. A protected path is never writable; a forbidden path is never writable
even if an allowed pattern matches; anything else is writable only if an allowed pattern matches. All path
decisions use one matcher with one specification ([path patterns](../operations/configuration-reference.md#path-patterns)).

### The central policy file (implemented)

The operator's policy is a YAML file, conventionally `barc-policy.yaml`. It is parsed by the same hardened pipeline
as repository configuration: same size limit, alias/tag/duplicate-key rejection, credential heuristic, strict keys
and `CFG00xx` source codes. Policy-specific errors use `POL0xxx`.

- **Explicit source only.** Precedence: the global `--policy <path>` option, then `BARC_POLICY_FILE`. BARC never
  searches the working directory or repository for a policy. Without either, the **built-in conservative policy**
  applies: no providers (nothing can spend), no network, no execution, no pull requests, no automatic
  authorization. BARC logs this at `Information` level.
- **Never from the repository.** A policy file whose real path (symbolic links resolved) is inside the analyzed
  repository is rejected (`POL0001`).
- **Credentials by name only.** `credential: { env: ANTHROPIC_API_KEY }`. Any other credential shape is a schema
  error, and credential-like values anywhere in the file are rejected (`CFG0010`).
- **Models are data.** Model ids are opaque strings mapped to tiers (`economy`, `standard`, `frontier`); BARC never
  checks them against a built-in list.
- **Overrides only narrow.** `repositories[].match` uses path-pattern syntax over `owner/name`. Per-repository
  budget limits and autonomy settings that would widen the organization policy are errors (`POL0107`).
- **Auditable.** `CentralPolicy.ContentHash` is `sha256:` over a canonical encoding of the policy content, not the
  raw bytes, so comments, key order and number formatting (`100` vs `100.0`) do not change it. File references are
  hashed as written, so the same policy has the same hash wherever it is stored. Run reports will record it.

Reference: [`examples/policy/barc-policy.yaml`](../../examples/policy/barc-policy.yaml),
[`schemas/barc-policy.v1.schema.json`](../../schemas/barc-policy.v1.schema.json),
[configuration reference](../operations/configuration-reference.md#central-policy-file). How the policy combines
with repository configuration is [BARC-014](../roadmap/tasks/BARC-014.md).

## 2. Why repository configuration is untrusted

The repository is the object BARC maintains. Its configuration can be changed by any writer, by a compromised
account, or proposed in a pull request. Consequences built into the design:

1. Configuration is read **from the default branch at the analyzed commit**, never from a proposal branch, so a
   pull request cannot change the policy under which it is evaluated.
2. The `.barc/` directory is a protected path: BARC never modifies its own configuration.
3. Parsing is defensive (section 3); a configuration that fails validation disables BARC for the repository
   rather than falling back to defaults.
4. There is no configuration key that can carry a credential, and credential-like values are rejected (`CFG0010`).

## 3. Loading pipeline (implemented)

```mermaid
flowchart TD
  A[Read file] -->|"> 256 KiB"| X1[CFG0002 too large]
  A --> B[Strict UTF-8 decode<br/>BOM tolerated]
  B -->|invalid| X2[CFG0001 unreadable]
  B --> C["Security scan (YAML event stream)"]
  C -->|"anchors, aliases, merge keys"| X3[CFG0004]
  C -->|explicit tags| X4[CFG0005]
  C -->|"depth > 16"| X5[CFG0006]
  C -->|duplicate or complex keys| X6[CFG0011 / CFG0007]
  C -->|"multiple documents, non-mapping root"| X7[CFG0012]
  C -->|credential-like value| X8[CFG0010]
  C --> D["Schema-bound deserialization<br/>(unknown keys rejected)"]
  D -->|mismatch| X9[CFG0007 with line/column]
  D --> E[Semantic validation and defaults]
  E -->|errors| X10["CFG01xx with path and line/column"]
  E --> F[Immutable BarcConfiguration]
```

Design choices:

- **The scanner runs before deserialization.** Expansion attacks (aliases) are rejected on the event stream, so
  no expanded structure is ever built. The same pass records the source location of every node path, which is
  how semantic diagnostics (e.g. `budget.limits.per_task`) report a line and column.
- **Strings for enumerations and durations in the raw model.** The deserializer only checks shape; the validator
  owns all semantics and produces precise, stable diagnostic codes.
- **Two models.** Mutable `Raw*` types exist only between deserialization and validation. The rest of BARC sees the
  immutable `BarcConfiguration` with defaults applied.
- **Honest capability warnings.** Enabling a capability this version does not implement produces `CFG0200`
  rather than silently pretending to work.

## 4. Safe defaults

| Setting | Default | Rationale |
|---|---|---|
| `capabilities.discovery` | `true` | Observation only; produces findings, never changes |
| `capabilities.execution`, `capabilities.pull_requests` | `false` | Modifying a repository is always opt-in |
| `providers` | none | No AI spend without explicit providers **and** budget limits (`CFG0100`) |
| `paths.allowed` | none | Nothing writable until listed |
| `risk.auto_authorize_max` | `none` | Every plan needs a human until the repository opts in |
| `pull_requests.draft` | `true` | Proposals start as drafts |

## 5. Schema evolution

- `schema_version` is a required integer. Additive, backward-compatible changes (new optional keys with safe
  defaults) stay within a version; anything else creates a new version.
- BARC supports the current and the previous schema version; `barc config migrate` rewrites files with a reviewable
  diff ([BARC-016](../roadmap/tasks/BARC-016.md)).
- Unknown keys are errors, so an older BARC reading a configuration that uses newer keys fails loudly. Each key's
  reference entry states the BARC version that introduced it.
- The JSON Schema in `schemas/` mirrors structure for editor support; tests keep the examples, schema and validator
  in agreement (`ExampleConfigurationTests`).

## 6. Explicit task definitions (planned)

`.barc/tasks/*.yaml` will let maintainers declare recurring or one-off maintenance tasks (for example "keep the
public API documentation in sync") with scope, acceptance criteria and validation commands
([BARC-012](../roadmap/tasks/BARC-012.md)). Task definitions are inputs to planning: they still pass
risk classification, budget checks and authorization like discovered work.

## 7. Open questions

- Should a repository be able to *require* a central policy (refuse to run under built-in defaults)? Proposed:
  yes, via a future `requires_central_policy` key. Still open (decision D9 in IMPLEMENTATION_STATUS.md); it would be
  an additive repository configuration key, so it does not block the policy file format.
