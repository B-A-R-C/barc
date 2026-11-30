---
id: BARC-096
title: "Reactive workflow: dependency updates and security advisories"
milestone: M9
priority: medium
status: planned
dependencies: [BARC-037, BARC-091]
optional_dependencies: []
complexity: medium
risk: medium
---

# BARC-096: Reactive workflow: dependency updates and security advisories

Milestone: [M9 — Autonomous Operation and Budget-Aware Scheduling](../roadmap.md#m9)

## Problem statement

Dependency updates and published security advisories require timely, careful responses. Existing bots open update
PRs, but maintainers still need impact analysis, validation and sometimes code changes to adopt a new version.

## Objective

Implement reactive workflows for `dependency-update` and `security-advisory` triggers that assess impact using the
offline manifest inventory ([BARC-037](BARC-037.md)), validate the update in the sandbox and, when policy allows,
propose the minimal change.

## Detailed implementation requirements

1. Normalized inputs: dependency update (ecosystem, package, from/to version, source PR if any) or advisory
   (identifier, affected package and version ranges, severity as published by the source).
2. Determine whether the repository is affected using the manifest/lock inventory; unaffected → informational
   finding only.
3. For affected packages, produce a finding (category `dependencies` or `security`) with evidence: manifest path,
   current version, fixed version range, advisory reference.
4. Risk: advisories default to at least `medium`; major-version updates default to `high`; lockfile-only patch
   updates may be `low` subject to path policy (lockfiles are often forbidden — respect `paths.forbidden`).
5. If an existing update PR (e.g. from Dependabot) already exists, BARC validates and comments with evidence rather
   than opening a duplicate (requires the platform port; otherwise record a finding).
6. Version resolution requires network access to registries; this happens only in sandbox commands explicitly
   allowed by central policy (`network: true`) and never in the controller.
7. Never downgrade a dependency to "fix" an advisory without human authorization.
8. Advisory data is treated as untrusted text; only structured fields are used for decisions.

## Relevant components

- `Barc.Core.Reactive.Dependencies` (new); dependency inventory analyzer (BARC-037); trigger model (BARC-091).

## Proposed approach

Start with the ecosystems covered by BARC-037; unsupported ecosystems produce an explicit "not supported" finding
rather than guesses.

## Expected artifacts

- `src/Barc.Core/Reactive/Dependencies/*.cs`, fixtures for NuGet and npm manifests, tests.

## Acceptance criteria

- [ ] An advisory for a package not present yields an informational, non-actionable record.
- [ ] An advisory for a present package yields a finding with manifest evidence and risk ≥ medium.
- [ ] When an existing update PR is detected, no duplicate proposal is created.
- [ ] Forbidden lockfiles are never modified; the task is `Blocked` with reason `forbidden-path`.
- [ ] Unsupported ecosystems are reported as such.

## Required tests

- Version range matching tests (inclusive/exclusive bounds, prerelease handling per ecosystem rules).
- Duplicate-PR detection with the platform fake.

## Security considerations

- Dependency poisoning: BARC never adds new dependencies in this workflow, only updates existing ones; registry
  access is sandboxed; install scripts disabled where the ecosystem supports it (e.g. `npm ci --ignore-scripts`).

## Documentation updates

- `docs/architecture/discovery-and-planning.md` (dependency and advisory workflows).
- `docs/security/threat-model.md` (dependency poisoning controls).

## Dependencies

- **Blocking** (must be done first):
  - [BARC-037](BARC-037.md) — Analyzer: offline dependency manifest inventory
  - [BARC-091](BARC-091.md) — Trigger model: schedule, manual and event triggers mapped to run types
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
