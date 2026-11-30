---
id: BARC-052
title: "Model selection resolver"
milestone: M5
priority: high
status: planned
dependencies: [BARC-049, BARC-014]
optional_dependencies: []
complexity: medium
risk: medium
---

# BARC-052: Model selection resolver

Milestone: [M5 — AI Provider Integration](../roadmap.md#m5)

## Problem statement

Repository configuration expresses model needs as activity → tier/effort/provider; central policy maps tiers to
concrete models and allowlists. Something must turn these into a concrete `ModelDescriptor` deterministically,
honoring capability requirements and never widening policy.

## Objective

Implement a model selection resolver that returns exactly one allowed model for an activity and capability set,
or a precise "no eligible model" result.

## Detailed implementation requirements

1. Inputs: `AgentActivity`, required `ModelCapabilities`, repository `ModelSettings` (default + activity
   overrides), effective policy (tier → ordered model list per provider, model allowlist, disabled providers).
2. Resolution order: activity override → default; provider constraint (if set) must be enabled in effective
   policy; explicit `model` must be in the central allowlist; otherwise take the first model of the tier mapping
   that satisfies all required capabilities.
3. Output: `ModelSelectionResult` = selected descriptor + explanation trail (each rule applied), or `NoEligibleModel`
   with reasons per candidate.
4. Reasoning effort: mapped through the descriptor's effort mapping; if unsupported, the result records
   `EffortIgnored` (not an error) unless policy marks effort as required.
5. Deterministic: same inputs ⇒ same selection; no randomness, no availability probing.
6. Resolution never consults price; budget checks are the gateway's job ([BARC-056](BARC-056.md)).

## Relevant components

- `src/Barc.Core/Providers/ModelSelectionResolver.cs`; effective policy from [BARC-014](BARC-014.md).

## Proposed approach

Pure function with an explanation log reused by `barc config explain` ([BARC-015](BARC-015.md)).

## Expected artifacts

- Resolver, result types, table-driven tests.

## Acceptance criteria

- [ ] An explicit model not on the central allowlist is never selected.
- [ ] A repository cannot select a provider disabled centrally.
- [ ] Requiring `StructuredOutput` skips models lacking it and selects the next in tier order.
- [ ] `NoEligibleModel` lists every rejected candidate with a reason.

## Required tests

- Table-driven cases for override precedence, allowlists, capability filtering, effort mapping, determinism.

## Security considerations

Prevents repository content from routing work to unapproved models or accounts.

## Documentation updates

- `docs/architecture/ai-providers.md` — model selection.
- `docs/operations/configuration-reference.md` — `models.*` semantics.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-049](BARC-049.md) — Provider abstraction: capabilities, model descriptors and request/response contracts
  - [BARC-014](BARC-014.md) — Effective policy computation: restrictive merge of central policy and repository configuration
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.

