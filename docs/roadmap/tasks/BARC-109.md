---
id: BARC-109
title: "External security review and threat-model verification"
milestone: M11
priority: critical
status: planned
dependencies: [BARC-103, BARC-105]
optional_dependencies: [BARC-104, BARC-108]
complexity: large
risk: medium
---

# BARC-109: External security review and threat-model verification

Milestone: [M11 — Production Hardening](../roadmap.md#m11)

## Problem statement

Internal tests and the adversarial corpus are necessary but not sufficient for a tool that holds repository write
credentials and spending authority. A 1.0 release needs an independent review of design and implementation.

## Objective

Commission or organize an independent security review of BARC against its threat model, resolve findings, and
publish a summary.

## Detailed implementation requirements

1. Prepare a review package: threat model, trust-boundary diagrams, ADRs, list of security controls with code
   locations and tests, adversarial corpus results ([BARC-103](BARC-103.md)), supply-chain evidence ([BARC-105](BARC-105.md)).
2. Scope: controller/runner boundary, credential handling, policy evaluation, change-set enforcement, GitHub
   publishing and event handling, budget enforcement, parsers.
3. Reviewer must be independent of the code authors (external party or community reviewers who did not write the
   reviewed components); record reviewer independence.
4. Track every finding as a task with severity; critical and high findings are fixed before 1.0; medium findings are
   fixed or have documented, accepted risk.
5. Update the threat model where reality differs from design.
6. Publish a summary (findings by severity and status) in `docs/security/`; detailed exploit info only after fixes.

## Relevant components

- All security-relevant components; `docs/security/threat-model.md`; `SECURITY.md`.

## Proposed approach

Run a tabletop walk-through of each threat-model entry against code, then hand the package to the independent reviewer.

## Expected artifacts

- Review package, findings tracker, published summary, updated threat model.

## Acceptance criteria

- [ ] Review completed by a documented independent reviewer.
- [ ] Zero open critical/high findings.
- [ ] Every threat-model entry lists its implemented controls and test evidence.
- [ ] Summary published.

## Required tests

- Regression tests for every fixed finding.

## Security considerations

- Coordinate disclosure per `SECURITY.md`; do not publish unfixed issue details.

## Documentation updates

- `docs/security/threat-model.md`, `SECURITY.md`, `IMPLEMENTATION_STATUS.md`.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-103](BARC-103.md) — Prompt-injection and malicious-repository test corpus
  - [BARC-105](BARC-105.md) — Release supply chain: SBOM, signed artifacts and provenance attestations
- **Optional** (useful, not required):
  - [BARC-104](BARC-104.md) — Fuzzing of parsers: configuration, SARIF and model output
  - [BARC-108](BARC-108.md) — Coding CLI adapter evaluation inside the sandbox with a credential-injecting proxy

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
- Maintainers sign off that all critical/high findings are resolved.
