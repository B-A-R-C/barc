---
id: BARC-064
title: "Rule-based risk classifier (AI may raise, never lower, risk)"
milestone: M6
priority: critical
status: planned
dependencies: [BARC-014, BARC-060]
optional_dependencies: []
complexity: medium
risk: high
---

# BARC-064: Rule-based risk classifier (AI may raise, never lower, risk)

Milestone: [M6 — Discovery and Planning](../roadmap.md#m6)

## Problem statement

Risk determines whether a task may be authorized by policy or needs a human. If a model could lower risk, an
injected instruction could turn a critical change into an "auto-approved low-risk" one.

## Objective

Implement a deterministic, rule-based risk classifier where model input can only raise risk.

## Detailed implementation requirements

1. Inputs: affected paths (planned and, later, actual diff), category, complexity, size estimates, effective
   policy risk rules (`risk.rules` ∩ central rules), built-in rules.
2. Built-in rules (non-configurable): changes to dependency manifests/lock files ≥ Medium; security category ≥ High;
   authentication/cryptography path heuristics ≥ High; public API surface files ≥ Medium; `Large` complexity ≥ High.
3. Result = maximum over all rules and any model-suggested risk; record each contributing rule.
4. Reclassification on actual diff in M7 ([BARC-075](BARC-075.md)) uses the same classifier; risk can rise after
   execution, which revokes policy authorization (task returns to `Planned`).
5. Path matching uses [BARC-011](BARC-011.md) semantics.

## Relevant components

- `src/Barc.Core/Planning/RiskClassifier.cs`, rule definitions.

## Proposed approach

Monotonic max over rules — easy to reason about and test with properties.

## Expected artifacts

- Classifier, built-in rules, explanation model, tests.

## Acceptance criteria

- [ ] Property test: adding any model suggestion never yields lower risk than without it.
- [ ] Repository `risk.rules` cannot lower a built-in or central minimum.
- [ ] Explanation lists every contributing rule.
- [ ] Higher risk on actual diff revokes policy authorization (integration test with lifecycle).

## Required tests

- Rule table cases; property tests; precedence across layers.

## Security considerations

Core control against autonomy escalation via injection or misconfiguration.

## Documentation updates

- `docs/architecture/discovery-and-planning.md` — risk classification.
- `docs/security/threat-model.md` — risk as an authorization control.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-014](BARC-014.md) — Effective policy computation: restrictive merge of central policy and repository configuration
  - [BARC-060](BARC-060.md) — Finding intake: normalization, evidence verification and deduplication
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.

