---
id: BARC-014
title: "Effective policy computation: restrictive merge of central policy and repository configuration"
milestone: M1
priority: critical
status: done
dependencies: [BARC-011, BARC-013]
optional_dependencies: []
complexity: medium
risk: high
---

# BARC-014: Effective policy computation: restrictive merge of central policy and repository configuration

Milestone: [M1 — Configuration, Policy and CLI](../roadmap.md#m1)

## Problem statement

BARC has a repository configuration ([BARC-004](BARC-004.md)) and will have a central policy
([BARC-013](BARC-013.md)), but no component computes what is actually permitted. Each consumer re-deriving the
combination would inevitably diverge and could let repository content widen authority.

## Objective

Implement a single pure function that computes the effective policy = built-in invariants ∩ central policy ∩
repository configuration, with per-value provenance.

## Detailed implementation requirements

1. `EffectivePolicyResolver.Resolve(BuiltInInvariants, CentralPolicy, BarcConfiguration, RepositoryIdentity)`
   returns `EffectivePolicy` plus diagnostics. Pure, deterministic, no I/O.
2. Combination rules (ADR-0006):
   - numeric limits (budgets, tokens, timeouts, concurrency, `max_open`, `max_findings_per_run`): minimum of all
     layers that set a value; unset at a layer means "no additional restriction", except that money limits unset
     in **every** layer mean zero;
   - booleans permissions (`execution`, `pull_requests`, command `network`): logical AND;
   - allowlists (providers, models, network hosts, review integrations): intersection;
   - path permissions: writable = repo `paths.allowed` − repo `paths.forbidden` − central forbidden − protected;
   - `required_approvals`: maximum; `auto_authorize_max`: minimum of repository, central `max_auto_authorize`
     and the built-in ceiling (`medium`); risk rules: union (a rule can only raise risk).
3. Central per-repository overrides (`repositories[].match`) apply before intersection; `match` uses the
   BARC-011 matcher on `owner/name`.
4. Every effective value carries `Provenance { Layer: BuiltIn|Central|CentralRepositoryOverride|Repository, Path }`.
5. When a repository requests something the central policy forbids (e.g. provider not allowed), emit a warning
   diagnostic (`POL1xxx`) — the request is narrowed, not an error, so repositories stay portable.
6. Currency mismatch between central and repository budgets is an **error** (no implicit conversion).

## Relevant components

- `Barc.Configuration` — `Policy/EffectivePolicy.cs`, `Policy/EffectivePolicyResolver.cs`,
  `Policy/BuiltInInvariants.cs` (protected paths, risk ceiling, no auto-merge, fail-closed unknown cost).
- `Barc.Core.Paths` ([BARC-011](BARC-011.md)).

## Proposed approach

Model each policy dimension as a small `Combine` function with property-based tests proving the narrowing
property: for any inputs, the effective value is never more permissive than any single layer.

## Expected artifacts

- Resolver, model and invariant types; `tests/Barc.Configuration.Tests/Policy/EffectivePolicyTests.cs`.

## Acceptance criteria

- [x] For every dimension in requirement 2, a test shows repository configuration cannot widen central policy
      and central policy cannot widen built-in invariants.
- [x] Money limits absent in all layers resolve to zero (no spend).
- [x] Protected paths are never writable in the effective policy, regardless of inputs.
- [x] Every effective value has provenance pointing to the deciding layer and key path.
- [x] Currency mismatch produces an error; narrowing produces warnings.
- [x] The resolver performs no I/O (enforced by taking only in-memory models).

## Required tests

- Table-driven tests per dimension; randomized property test (≥ 1,000 generated layer combinations) asserting
  monotonic narrowing.
- Per-repository override matching tests.
- Golden test: `examples/dotnet-library` + `examples/policy` → expected effective policy snapshot.

## Implementation notes

- **Repository identity is a separate, trusted input** (`RepositoryPath` `owner/name` from the controller). The
  untrusted `repository.name` key is ignored, so a repository cannot pose as another name to escape an override.
- **Dimensions without a central key in schema v1** (forbidden paths, tokens, timeouts, concurrency, review
  integrations) take the repository value, bounded by built-in invariants, with `Repository` provenance. Future
  central keys combine by the same `Min`/`And` functions. "Intersection" for review integrations and "central
  forbidden paths" therefore currently have only one layer.
- **Ties name the most authoritative layer.** Pull-request provenance carries execution's real cause: a test caught
  it pointing at the repository when central policy had forbidden execution.
- **Currency.** A repository without money limits adopts the central currency; a mismatch is an error only when
  the repository actually sets limits, since the `USD` default cannot be told apart from a deliberate choice.
- **Provider mismatch** (same id, different kind or billing) makes the provider unusable (`POL1002`) instead of
  silently adopting the central definition, so the repository's assumptions about billing are never violated.
- **`EffectivePolicyJson`** renders the policy with provenance for the golden test and for BARC-015.
- **Property test:** 1,000 generated YAML layer pairs go through the real loaders; execution, pull requests,
  autonomy, all four money limits, override application and write permission are checked for narrowing.

## Security considerations

This is the central authorization computation; treat changes to it as high risk (it is listed in BARC's own
`risk.rules`). Fail closed: any inconsistency that cannot be narrowed safely is an error that prevents runs.

## Documentation updates

- `docs/architecture/configuration.md` — combination table (normative).
- `docs/operations/configuration-reference.md` — note per key how it combines with central policy.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-011](BARC-011.md) — Glob path matcher with specified, tested semantics
  - [BARC-013](BARC-013.md) — Central operator policy file: model, loading and validation
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
- The combination table in `docs/architecture/configuration.md` and the resolver tests list the same dimensions.
