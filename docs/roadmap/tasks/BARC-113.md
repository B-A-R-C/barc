---
id: BARC-113
title: "Dogfooding period on BARC's own repository with measured outcomes"
milestone: M12
priority: high
status: planned
dependencies: [BARC-087, BARC-090, BARC-097]
optional_dependencies: []
complexity: medium
risk: low
---

# BARC-113: Dogfooding period on BARC's own repository with measured outcomes

Milestone: [M12 — First Stable Release](../roadmap.md#m12)

## Problem statement

Claims that BARC improves repositories must be backed by evidence from real use. BARC's own repository is the most
natural first production target: maintainers understand the code and the stakes are contained.

## Objective

Run BARC on its own repository for a defined period with the MVP capabilities enabled, measure outcomes with the
metrics of [BARC-097](BARC-097.md), and feed findings back into the roadmap.

## Detailed implementation requirements

1. Duration: at least 8 consecutive weeks on the release candidate line.
2. Configuration: `.barc/config.yaml` with execution and pull requests enabled for `src/**`, `tests/**`, `docs/**`
   (excluding `docs/decisions/**`), `risk.auto_authorize_max: low`, a monthly budget set by maintainers.
3. All proposals reviewed by maintainers through normal PR review; acceptance/rejection reasons recorded with labels.
4. Weekly metrics snapshot committed to `docs/roadmap/dogfooding/` (or attached to a tracking issue): accepted,
   rejected, acceptance rate, revert rate, validation success rate, cost per accepted improvement, duplicate findings.
5. Every incident (bad proposal, policy surprise, budget anomaly, flaky behavior) becomes a task.
6. Exit criteria (proposed, to be confirmed by maintainers before start): ≥ 10 accepted improvements; acceptance
   rate ≥ 50 %; zero security incidents; zero budget limit violations; revert rate ≤ 10 %.

## Relevant components

- `.barc/config.yaml`, GitHub Actions workflows (BARC-087), metrics (BARC-097).

## Proposed approach

Start with discovery-only for one week to calibrate thresholds, then enable execution.

## Expected artifacts

- Weekly snapshots, incident tasks, final dogfooding report with measured numbers.

## Acceptance criteria

- [ ] 8 weeks of snapshots exist.
- [ ] Final report states measured values for each exit criterion and whether it was met.
- [ ] All incidents are tracked as tasks with links.

## Required tests

- None new; relies on production metrics. The metrics computation itself is tested in BARC-097.

## Security considerations

- The dogfooding installation uses the documented least-privilege GitHub App permissions; `docs/decisions/**`,
  `SECURITY.md`, `LICENSE` remain forbidden paths.

## Documentation updates

- `docs/roadmap/roadmap.md` (outcome), `IMPLEMENTATION_STATUS.md`, `README.md` (evidence-based claims only).

## Dependencies

- **Blocking** (must be done first):
  - [BARC-087](BARC-087.md) — GitHub Actions packaging with a two-job privilege split
  - [BARC-090](BARC-090.md) — Run orchestrator: end-to-end pipeline with checkpoints and resume
  - [BARC-097](BARC-097.md) — Outcome measurement and engineering metrics
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
- Exit criteria were agreed by maintainers before the period started and are reported honestly, including misses.
