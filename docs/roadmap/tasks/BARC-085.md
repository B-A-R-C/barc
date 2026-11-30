---
id: BARC-085
title: "Check runs and status reporting"
milestone: M8
priority: medium
status: planned
dependencies: [BARC-027, BARC-082]
optional_dependencies: []
complexity: small
risk: low
---

# BARC-085: Check runs and status reporting

Milestone: [M8 — GitHub Integration](../roadmap.md#m8)

## Problem statement

Maintainers should see BARC's validation status in the platform's native UI (checks on the proposal's head
commit) and in workflow summaries, without opening artifacts.

## Objective

Report validation and policy results as platform status reports (GitHub check runs where available, commit
statuses as fallback) and as a GitHub Actions job summary.

## Detailed implementation requirements

1. `StatusReporter` maps a `ValidationResult` ([BARC-076](BARC-076.md)) and change-set policy result to a neutral
   `StatusReport` (name `barc/validation`, state, summary, details) via the port ([BARC-081](BARC-081.md)).
2. GitHub adapter: create/update a check run on the head SHA with conclusion `success`/`failure`/`neutral`
   (incomplete) and a Markdown summary; fall back to commit statuses when check-run creation is not permitted.
   Verify required App permissions and API limits against current GitHub documentation.
3. Summary content generated from the run report model ([BARC-027](BARC-027.md)) with the same escaping rules as
   [BARC-084](BARC-084.md); bounded length.
4. In Actions, also write the Markdown summary to the file named by `GITHUB_STEP_SUMMARY` when present.
5. Status reporting failures never change the task verdict; they are logged and reported as warnings.

## Relevant components

- `Barc.Core.Platforms.StatusReporter`; GitHub adapter; run report renderer.

## Proposed approach

Reuse the proposal body renderer's sections; keep the mapping from verdict to conclusion a pure, tested function.

## Expected artifacts

- `StatusReporter`, GitHub check-run adapter, step-summary writer.

## Acceptance criteria

- [ ] Verdicts `passed`/`failed`/`incomplete` map to `success`/`failure`/`neutral` (table test).
- [ ] A permission error on check runs falls back to a commit status.
- [ ] The step summary file is written when `GITHUB_STEP_SUMMARY` is set and untouched otherwise.
- [ ] Reporting errors do not alter task state.

## Required tests

- Mapping tests; fake HTTP tests for create/update/fallback; summary escaping and truncation.

## Security considerations

Check-run text is rendered to anyone with read access; apply the same escaping and secret redaction as PR bodies.
Use a token scoped to `checks: write` only ([BARC-082](BARC-082.md)).

## Documentation updates

- `docs/integrations/github.md` — status reporting.
- `docs/operations/github-actions.md` — job summary output.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-027](BARC-027.md) — Run report model, JSON schema and Markdown rendering
  - [BARC-082](BARC-082.md) — GitHub App authentication with least-privilege installation tokens
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
