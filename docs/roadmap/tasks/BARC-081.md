---
id: BARC-081
title: "Source control platform port"
milestone: M8
priority: critical
status: planned
dependencies: [BARC-021]
optional_dependencies: []
complexity: medium
risk: medium
---

# BARC-081: Source control platform port

Milestone: [M8 — GitHub Integration](../roadmap.md#m8)

## Problem statement

GitHub is the first platform, not a permanent dependency. Without a platform-neutral port, publishing,
reconciliation and event handling would hard-code GitHub concepts into core logic and block GitLab or Azure
DevOps support later.

## Objective

Define a source control platform port in `Barc.Core` covering the operations BARC needs, with platform-neutral
models and capability flags, plus an in-memory fake for tests.

## Detailed implementation requirements

1. `ISourceControlPlatform` in `Barc.Core.Platforms` with operations: get repository info (default branch, head
   SHA, visibility), get file at ref, create branch from SHA, push commits (from a verified change set), open/update
   change proposal (pull/merge request), list BARC proposals (by label/trailer), get proposal state
   (open/closed/merged, merged-by actor kind), create/update status report (check run or commit status), create issue.
2. Neutral models: `ChangeProposal` (id, url, state, head branch, base, labels, author identity, merged_by kind),
   `StatusReport` (name, state, summary, details URL), `PlatformIdentity` (user/app, id).
3. `PlatformCapabilities` (e.g. `SupportsCheckRuns`, `SupportsDraftProposals`, `SupportsAppIdentity`) so callers
   degrade explicitly instead of assuming GitHub semantics.
4. Errors: typed results for `not_found`, `forbidden`, `conflict` (branch exists, stale head), `rate_limited`
   (with retry-after), `transient`.
5. All write operations take an idempotency key ([BARC-024](BARC-024.md)) and return the existing object when
   repeated.
6. `InMemoryPlatform` fake implementing the full port for deterministic tests.

## Relevant components

- `Barc.Core.Platforms` (new namespace); used by M8 adapters and M9 orchestration.

## Proposed approach

Derive the port from use cases (publish, reconcile, report, intake) rather than from the GitHub API surface; keep
it small and add methods only when a task needs them.

## Expected artifacts

- Port interfaces, models, capability flags, `InMemoryPlatform`, contract test base class reusable by adapters.

## Acceptance criteria

- [ ] `Barc.Core.Platforms` contains no GitHub-specific names or types (architecture test with a forbidden-word list such as `GitHub`, `Octokit`).
- [ ] A reusable contract test suite passes against `InMemoryPlatform`.
- [ ] Repeated write calls with the same idempotency key produce one object.

## Required tests

- Contract test suite (abstract base) covering every operation and error type; idempotency tests.

## Security considerations

The port must make the acting identity explicit on every write so audits can attribute actions; no operation may
accept raw credentials — authentication is the adapter's concern ([BARC-082](BARC-082.md)).

## Documentation updates

- `docs/architecture/extensibility.md` — platform port.
- `docs/integrations/github.md` — mapping of port operations to GitHub concepts (planned).

## Dependencies

- **Blocking** (must be done first):
  - [BARC-021](BARC-021.md) — Task aggregate completion: plans, attempts, authorization records and risk changes
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
