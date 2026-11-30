---
id: BARC-099
title: "GitHub review adapter: required reviewers, CODEOWNERS and branch protection awareness"
milestone: M10
priority: high
status: planned
dependencies: [BARC-082, BARC-098]
optional_dependencies: []
complexity: medium
risk: medium
---

# BARC-099: GitHub review adapter: required reviewers, CODEOWNERS and branch protection awareness

Milestone: [M10 — Review Integrations](../roadmap.md#m10)

## Problem statement

Most BARC users will rely on the hosting platform's own review controls: pull request reviews, CODEOWNERS and
branch protection or rulesets. BARC needs to read these as review decisions and requirements, without assuming it
can configure or bypass them.

## Objective

Implement the GitHub adapter for the review gateway ([BARC-098](BARC-098.md)): map pull request reviews to
`ReviewDecision`s, read required-review settings, and report when platform requirements are weaker than BARC's
effective policy.

## Detailed implementation requirements

1. Map PR reviews (`APPROVED`, `CHANGES_REQUESTED`, `COMMENTED`, `DISMISSED`) to decisions; `COMMENTED` → no
   decision; `DISMISSED` → ignored. Bind each decision to the reviewed commit SHA and map to change-set hash.
2. Reviewer identity: GitHub user id (numeric, not login) and account type; Apps and bots are `ai`/`system`
   reviewers, never `human`.
3. Identify BARC's own App identity and exclude its reviews entirely.
4. Read branch protection/rulesets for the default branch where the installation token permits (required approving
   review count, CODEOWNERS requirement, dismissal of stale reviews). If not readable, record `unknown`, not `none`.
5. Compare platform requirements with effective policy; if the platform requires fewer approvals than BARC policy,
   add a visible warning to the PR body and the run report (BARC cannot enforce merge blocking itself).
6. Determine CODEOWNERS owners for changed files (parse `CODEOWNERS` from default branch; size-limited) and request
   reviews from them when the App has permission; otherwise list them in the PR body.
7. Use only documented REST endpoints; respect rate limits through the shared platform client.

## Relevant components

- `Barc.Integrations.GitHub.Review` (new); GitHub App auth (BARC-082); review port (BARC-098).

## Proposed approach

Treat GitHub as the source of record for human decisions; BARC never stores "approval" it cannot attribute to a
platform review event. Use recorded API fixtures for tests.

## Expected artifacts

- `src/Barc.Integrations.GitHub/Review/*.cs`, recorded fixtures, tests.

## Acceptance criteria

- [ ] Reviews on an older commit do not count toward the current change set.
- [ ] Bot/App reviews never map to `human`.
- [ ] Unreadable branch protection is reported as `unknown` with a warning.
- [ ] A weaker platform requirement than BARC policy produces a PR-body warning.
- [ ] CODEOWNERS parsing handles comments, globs and last-match-wins ordering.

## Required tests

- Fixture-based mapping tests for each review state.
- CODEOWNERS precedence tests.
- Identity tests: user, bot, BARC's own App.

## Security considerations

- Least privilege: reading reviews requires pull request read; requesting reviewers requires pull request write —
  requested only in the publish job.
- CODEOWNERS is repository content; it is parsed with size and line limits and never executed.

## Documentation updates

- `docs/integrations/github.md` (review mapping, required permissions).
- `docs/integrations/review-systems.md` (GitHub adapter).

## Dependencies

- **Blocking** (must be done first):
  - [BARC-082](BARC-082.md) — GitHub App authentication with least-privilege installation tokens
  - [BARC-098](BARC-098.md) — Review gateway port, decision model and independence rules
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
