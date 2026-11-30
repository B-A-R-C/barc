---
id: BARC-059
title: "Opt-in live provider conformance suite"
milestone: M5
priority: medium
status: planned
dependencies: [BARC-054, BARC-055]
optional_dependencies: []
complexity: medium
risk: low
---

# BARC-059: Opt-in live provider conformance suite

Milestone: [M5 — AI Provider Integration](../roadmap.md#m5)

## Problem statement

Fixture-based adapter tests cannot detect vendor API changes. Maintainers need an opt-in way to verify adapters
against real providers without making CI depend on secrets or spend.

## Objective

Provide a live conformance suite that runs the provider contract tests against real endpoints when explicitly
enabled and funded.

## Detailed implementation requirements

1. Separate test project `tests/Barc.Providers.Conformance.Tests`, excluded from the default solution test run
   (or skipped unless `BARC_LIVE_PROVIDER_TESTS=1`).
2. Uses the real gateway with a dedicated tiny budget (central policy fixture), price table supplied by the
   operator running the suite; refuses to run without both.
3. Cases: plain completion, tool call round-trip, structured output (if declared), usage reporting present,
   cancellation, invalid credential error mapping.
4. Produces a report (JSON) of which declared capabilities were confirmed; mismatches fail the run.
5. A manual GitHub Actions workflow (`workflow_dispatch`) using environment-protected secrets, never on PRs.

## Relevant components

- New test project; `.github/workflows/provider-conformance.yml`.

## Proposed approach

Reuse the contract test base class; keep prompts minimal to limit cost.

## Expected artifacts

- Test project, workflow, documentation for running locally.

## Acceptance criteria

- [ ] Default `dotnet test --solution Barc.slnx` does not run live tests and needs no secrets.
- [ ] Suite refuses to start without budget and price table.
- [ ] Workflow is manual-only, uses a protected environment and read-only `contents` permission.

## Required tests

- The suite itself; plus a unit test that the skip guard works.

## Security considerations

Secrets only in a protected environment; no fork/PR triggers.

## Documentation updates

- `docs/development/getting-started.md` — running live conformance tests.
- `docs/operations/github-actions.md` — conformance workflow.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-054](BARC-054.md) — Anthropic Messages API adapter (direct API)
  - [BARC-055](BARC-055.md) — OpenAI Responses API adapter (direct API)
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.

