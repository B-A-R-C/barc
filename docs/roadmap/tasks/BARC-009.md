---
id: BARC-009
title: "Configure repository protections: branch protection, required checks, CODEOWNERS, private vulnerability reporting"
milestone: M0
priority: high
status: planned
dependencies: [BARC-006]
optional_dependencies: []
complexity: small
risk: low
---

# BARC-009: Configure repository protections: branch protection, required checks, CODEOWNERS, private vulnerability reporting

Milestone: [M0 — Project Foundation](../roadmap.md#m0)

## Problem statement

Branch protection, required status checks and code ownership are repository settings that cannot be committed as code, but BARC's own security model assumes them.

## Objective

Configure GitHub repository protections for `B-A-R-C/barc`.

## Detailed implementation requirements

1. Protect `main`: require pull requests, at least one approving review, required CI status checks for all three OS jobs, linear history, no force pushes or deletions.
2. Add `.github/CODEOWNERS` requiring maintainer review for `docs/decisions/**`, `src/Barc.Core/Tasks/**`, `src/Barc.Configuration/**`, `.github/**`, `SECURITY.md`.
3. Enable private vulnerability reporting, secret scanning and push protection, Dependabot alerts.
4. Document the settings in `docs/operations/github-actions.md`.

## Relevant components

GitHub repository settings (admin), `.github/CODEOWNERS`.

## Proposed approach

Requires a maintainer with admin rights; cannot be performed by a coding agent. Record the applied settings in documentation.

## Expected artifacts

- `.github/CODEOWNERS`
- Documented settings

## Acceptance criteria

- [ ] Direct pushes to `main` are rejected.
- [ ] A PR cannot merge without green CI on all OS jobs and an approval.
- [ ] Private vulnerability reporting is enabled and `SECURITY.md` points to it.

## Required tests

- Manual verification: attempt a direct push and a merge without approval on a test branch.

## Security considerations

CODEOWNERS entries must cover security-relevant paths; maintainers' accounts should use 2FA.

## Documentation updates

- `docs/operations/github-actions.md`, `SECURITY.md`

## Dependencies

- **Blocking** (must be done first):
  - [BARC-006](BARC-006.md) — Continuous integration workflow
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
- Blocked on BARC-006 (required checks must exist before they can be required).
