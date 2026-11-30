# Configuration and policy architecture

> **Status:** Implemented in 0.1: repository configuration schema v1, its loader, hostile-input defenses and
> semantic validation (`barc config validate`). Planned: central operator policy
> ([BARC-013](../roadmap/tasks/BARC-013.md)), effective policy computation ([BARC-014](../roadmap/tasks/BARC-014.md)),
> path matching semantics ([BARC-011](../roadmap/tasks/BARC-011.md)), task definition files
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
| Central policy (planned) | Operator of the BARC installation | Allowed providers and models, tier→model mapping, price table, organization budgets, network allowlist, maximum autonomy | Trusted |
| Repository configuration | Anyone who can change the default branch | Capabilities, budgets, writable paths, commands, risk rules, review requirements | **Untrusted** |

Combination rules ([BARC-014](../roadmap/tasks/BARC-014.md)): numeric limits take the minimum (requirement counts
such as `review.required_approvals` take the maximum), money limits unset in every layer resolve to zero, allowlists the
intersection, deny-lists the union, boolean permissions the logical AND, risk thresholds the more conservative value.
Each effective value records its provenance so `barc config explain` can show why a value applies.

Already enforced without central policy: repository configuration cannot list a protected path as writable
(`CFG0107`) and cannot permit automatic authorization above `medium` (`CFG0113`).

**Write permission precedence** (implemented as `Barc.Core.Paths.WritablePathPolicy`, [BARC-011](../roadmap/tasks/BARC-011.md)):
protected paths > `forbidden` > `allowed`. A protected path is never writable; a forbidden path is never writable
even if an allowed pattern matches; anything else is writable only if an allowed pattern matches. All path
decisions use one matcher with one specification ([path patterns](../operations/configuration-reference.md#path-patterns)).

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
  yes, via a future `requires_central_policy` key; decision deferred to BARC-013.
- Format of the central policy file: YAML with the same safe subset is proposed for consistency (BARC-013).
