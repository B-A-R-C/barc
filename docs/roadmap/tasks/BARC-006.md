---
id: BARC-006
title: "Continuous integration workflow"
milestone: M0
priority: high
status: done
dependencies: [BARC-002]
optional_dependencies: []
complexity: small
risk: low
---

# BARC-006: Continuous integration workflow

Milestone: [M0 — Project Foundation](../roadmap.md#m0)

## Problem statement

Quality gates are only effective if they run on every change, on every supported platform.

## Objective

Run restore (locked), format check, build, tests and BARC's own configuration validation on Linux, Windows and macOS for every push and pull request.

## Detailed implementation requirements

1. Workflow `.github/workflows/ci.yml` with `permissions: contents: read`.
2. Actions pinned to full commit SHAs (checkout v7.0.1, setup-dotnet v6.1.0, upload-artifact v7.0.2).
3. `persist-credentials: false`; concurrency group; timeouts.
4. Upload TRX test results.
5. Dependabot for GitHub Actions and NuGet.

## Relevant components

`.github/workflows/ci.yml`, `.github/dependabot.yml`.

## Proposed approach

Single job with an OS matrix; formatting checked on Linux only to avoid line-ending noise.

## Expected artifacts

- `.github/workflows/ci.yml`
- `.github/dependabot.yml`

## Acceptance criteria

- [x] Workflow syntax valid and steps reproduced locally on Linux.
- [x] First run green on all three operating systems on GitHub ([run 46389682613](https://github.com/B-A-R-C/barc/actions/runs/46389682613): 205/205 tests on ubuntu, windows and macos).
- [ ] CI status required for merging — tracked by BARC-009, not a blocker for this task.

## Required tests

- The workflow runs the full test suite; no separate tests for the workflow itself.

## Security considerations

No secrets; no `pull_request_target`; read-only token; SHA pinning (ADR-0004, ADR-0013).

## Documentation updates

- `docs/operations/github-actions.md`

## Dependencies

- **Blocking** (must be done first):
  - [BARC-002](BARC-002.md) — .NET solution, shared build settings, analyzers and central package management
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
- Completed: first green run observed on pull request B-A-R-C/barc#1.
