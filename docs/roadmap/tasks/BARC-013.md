---
id: BARC-013
title: "Central operator policy file: model, loading and validation"
milestone: M1
priority: critical
status: done
dependencies: [BARC-004]
optional_dependencies: []
complexity: medium
risk: medium
---

# BARC-013: Central operator policy file: model, loading and validation

Milestone: [M1 — Configuration, Policy and CLI](../roadmap.md#m1)

## Problem statement

ADR-0006 requires a central (operator) policy layer that repository content can never widen, holding provider
references, model allowlists and tier mappings, budgets, network allowlists and autonomy ceilings. Nothing in the
codebase represents it yet; without it BARC can only use built-in defaults.

## Objective

Define, load and validate the central policy file, versioned and fail-closed, and pass it to the controller
without it ever being read from the analyzed repository.

## Detailed implementation requirements

1. **Format:** YAML with the same safe subset and strict binding as repository configuration, file
   conventionally named `barc-policy.yaml`, `schema_version: 1`.
2. **Location / passing:** the controller reads the policy only from an explicit source, in precedence order:
   `--policy <path>` global CLI option, then the `BARC_POLICY_FILE` environment variable. There is **no** search
   in the working directory or repository. If neither is set, BARC uses the built-in conservative policy
   (no providers usable, no network, no execution) and says so at `Information` level.
3. Reject a policy file located inside the repository root being analyzed (resolved real path), with a dedicated
   error, to prevent repositories from supplying their own "central" policy.
4. **Schema v1 sections:**
   ```yaml
   schema_version: 1
   organization: { id: example-org }
   autonomy: { max_auto_authorize: low, allow_execution: true, allow_pull_requests: true }
   providers:
     - id: anthropic
       kind: direct-api
       billing: api-usage
       credential: { env: ANTHROPIC_API_KEY }     # reference only; value never in the file
       models:                                   # allowlist + tier mapping (data, not code)
         - { id: <vendor-model-id>, tiers: [standard, frontier] }
   price_table: ./prices.yaml                    # consumed by BARC-042
   budget:
     currency: USD
     limits: { per_run: 10, daily: 25, monthly: 300 }
   network:
     allowed_hosts: [api.nuget.org]              # for sandbox commands requesting network
   repositories:                                 # optional per-repository overrides (only narrow)
     - match: example-org/payments-*
       budget: { limits: { monthly: 50 } }
   ```
5. Credential references support `env:` only in v1; literal secret values are a schema error and the secret
   heuristic (`SecretPatterns`) applies to all values.
6. Model ids are opaque strings; no validation against a hardcoded list.
7. The loaded `CentralPolicy` model is immutable and exposes a content hash (SHA-256 of canonical bytes) recorded
   in run reports for auditability.

## Relevant components

- `Barc.Configuration` — new `Policy/` namespace (`CentralPolicy`, `CentralPolicyLoader`, raw DTOs, validator).
- `Barc.Cli` — global `--policy` option; `barc policy validate --path` command.
- Consumers: [BARC-014](BARC-014.md), [BARC-042](BARC-042.md), [BARC-051](BARC-051.md), [BARC-052](BARC-052.md).

## Proposed approach

Reuse the strict YAML reader extracted in [BARC-012](BARC-012.md) (or extract it here if this task lands first).
Use a `POL0xxx` diagnostic code range. Built-in default policy is a C# constant model, covered by a test that pins
its conservative values.

## Expected artifacts

- `src/Barc.Configuration/Policy/*.cs`, `schemas/barc-policy.v1.schema.json`
- `examples/policy/barc-policy.yaml` (with placeholder model ids clearly marked as placeholders)
- CLI: `barc policy validate`

## Acceptance criteria

- [x] Policy is loaded only from `--policy` or `BARC_POLICY_FILE`; a test proves no implicit lookup occurs.
- [x] A policy file inside the analyzed repository is rejected.
- [x] A literal credential value anywhere in the file is rejected; `credential.env` names are accepted.
- [x] Missing policy yields the built-in conservative policy, pinned by a test.
- [x] `barc policy validate` exit codes follow the CLI contract (0/1/3).
- [x] Example policy passes the validator and JSON Schema.

## Required tests

- Loader tests per section; unknown keys; duplicate provider ids; tier references to unknown tiers.
- Precedence test: `--policy` overrides `BARC_POLICY_FILE`.
- Content hash stability test (same content, different whitespace in comments → document that hash is over
  canonical model, not raw bytes).

## Implementation notes

- **Shared reader.** The hardened YAML pipeline was extracted from `ConfigurationLoader` into `StrictYaml`, so the
  policy has exactly the same defenses: size limit, strict UTF-8, alias/tag/duplicate-key rejection, credential
  heuristic, strict keys. Source-level codes (`CFG00xx`) are shared; semantic codes are `POL0xxx`.
- **Inside-repository check resolves symbolic links.** `FileSystemPaths.IsInside` (now in `Barc.Core.Paths`) resolves
  every existing path component, including links that appear *inside link targets*, so no chain of links outside the
  repository can point into it unnoticed. The first version resolved only one level and failed on macOS CI, where
  `/var` links to `/private/var`; a regression test now builds that layout on every Unix runner. Cycles stop after
  40 hops with an `IOException`. The state store location check (BARC-022) uses the same helper.
- **Built-in policy = an empty policy file.** `schema_version: 1` alone has the same content hash as the built-in
  policy. The test pins its conservative values.
- **Content hash** is over a canonical encoding of the *model*. Decimal scale is normalized, because a test found
  that `100` and `100.0` hashed differently. Comments, key order and formatting do not change it. File references
  enter the hash **as written** (`PriceTableReference`), not as resolved absolute paths (`PriceTablePath`): CI found
  that the same policy otherwise hashed differently on each machine.
- **Repository overrides** use path-pattern syntax over `owner/name` and are validated to only narrow. Merging them
  into an effective policy is [BARC-014](BARC-014.md).
- **Missing file.** A named but missing policy file is an error (`CFG0001`, exit 3), never a silent fallback to the
  built-in policy.
- **Not added:** `requires_central_policy` (open decision D9; an additive repository-configuration key).
- **CLI.** The environment is injected through `CliContext`, so tests prove precedence without touching the
  process environment.

## Security considerations

The policy file is trusted input but still parsed defensively. It must never be committed with secrets; only
environment variable *names* are stored. Errors must not echo environment variable values.

## Documentation updates

- `docs/architecture/configuration.md` — central policy layer.
- `docs/operations/deployment.md` and `docs/operations/authentication-and-secrets.md` — how to supply the policy.
- `docs/reference/cli.md` — `--policy`, `barc policy validate`.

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
- The built-in default policy values are documented and match the pinned test.
