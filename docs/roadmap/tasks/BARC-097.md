---
id: BARC-097
title: "Outcome measurement and engineering metrics"
milestone: M9
priority: high
status: planned
dependencies: [BARC-027, BARC-086]
optional_dependencies: [BARC-095]
complexity: medium
risk: low
---

# BARC-097: Outcome measurement and engineering metrics

Milestone: [M9 — Autonomous Operation and Budget-Aware Scheduling](../roadmap.md#m9)

## Problem statement

BARC must demonstrate that it actually improves repositories at an acceptable cost. Counting pull requests or
changed lines rewards churn. Outcomes must be measured from what humans did with proposals and whether changes held.

## Objective

Define and compute outcome metrics from task history and reconciled platform outcomes, expose them in run reports,
`barc metrics` and telemetry, with explicit formulas and windows.

## Detailed implementation requirements

1. Metrics (per repository, per period, window default 30 days, computed over tasks whose terminal transition falls
   in the window):
   - **Accepted improvements** = count of tasks `Completed` (accepted by Human/External).
   - **Rejected proposals** = count of tasks reaching `Rejected` from `Review`.
   - **Acceptance rate** = accepted / (accepted + rejected-from-review).
   - **Validation success rate** = attempts whose required validation passed / attempts that reached `Validating`.
   - **Reverted changes** = accepted tasks whose change was reverted within 30 days (detected by revert commit
     referencing the BARC trailer, or by a follow-up task linking a regression, [BARC-095](BARC-095.md)).
   - **Revert rate** = reverted / accepted.
   - **Cost per accepted improvement** = sum of reported (not estimated) cost of all tasks in the window, including
     rejected and failed ones / accepted improvements; reported with `CostKind`.
   - **Average task duration** = median and p90 wall-clock from `Authorized` to `Review`.
   - **Duplicate findings** = findings suppressed by fingerprint dedup / total findings produced.
   - **Failed execution rate** = attempts ending `Failed` / attempts started.
   - **Review latency** = median time `Review` → terminal (human-side signal, reported not optimized).
2. Explicitly not reported as success metrics: lines changed, number of PRs opened, number of findings.
3. Metrics with denominators < 5 are shown as "insufficient data", not as percentages.
4. Measured improvement: for tasks with quantitative claims (performance, coverage), record before/after
   measurements from validation ([BARC-078](BARC-078.md)) and report the share of claims confirmed.
5. Output: `barc metrics [--window 30d] [--json]`; run report section; `Meter("Barc")` instruments.

## Relevant components

- `Barc.Core.Metrics` (new); state store queries; reconciliation (BARC-086); run report (BARC-027).

## Proposed approach

Compute metrics from persisted transitions (single source of truth) rather than maintaining counters, so metrics
can be recomputed after schema changes or store restoration.

## Expected artifacts

- `src/Barc.Core/Metrics/*.cs`, `src/Barc.Cli/Commands/MetricsCommand.cs`, JSON schema for metrics output.

## Acceptance criteria

- [ ] Each metric has a unit test against a fixture history with a hand-computed expected value.
- [ ] Cost per accepted improvement includes costs of rejected and failed tasks.
- [ ] Denominators below 5 render "insufficient data".
- [ ] No output contains LOC or PR-count "success" metrics.
- [ ] Metrics recomputed from the store match values emitted during runs.

## Required tests

- Fixture history spanning window boundaries.
- Revert detection via trailer-referenced revert commit fixture.

## Security considerations

- Metrics may reveal cost data; telemetry export follows the same redaction and opt-in rules as other telemetry.

## Documentation updates

- `docs/architecture/observability.md` (metric definitions — must match formulas here).
- `docs/reference/cli.md` (`barc metrics`).

## Dependencies

- **Blocking** (must be done first):
  - [BARC-027](BARC-027.md) — Run report model, JSON schema and Markdown rendering
  - [BARC-086](BARC-086.md) — Reconciliation of proposal outcomes into task states
- **Optional** (useful, not required):
  - [BARC-095](BARC-095.md) — Reactive workflow: CI failure investigation

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
- Metric definitions in `docs/architecture/observability.md` and code are verified identical by review checklist.
