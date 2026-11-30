# Contributing to BARC

Thank you for helping build BARC — Broad Autonomous Repository Care. BARC will act on other people's
repositories with real credentials and real budgets, so contributions are held to a high bar for correctness,
security and honesty about what is implemented.

> **Status:** BARC is in its bootstrap phase (0.1.0-alpha). Only configuration validation and the CLI
> skeleton exist. See [`IMPLEMENTATION_STATUS.md`](IMPLEMENTATION_STATUS.md).

## Before you start

1. Read the [architecture overview](docs/architecture/overview.md), the [threat model](docs/security/threat-model.md)
   and the [ADRs](docs/decisions/README.md). Accepted ADRs are binding.
2. Set up your environment with [getting started](docs/development/getting-started.md).
3. Follow the [coding conventions](docs/development/coding-conventions.md).

## Picking a task

Work is planned as small, independently verifiable tasks in [`docs/roadmap/tasks/`](docs/roadmap/tasks/),
indexed in [`docs/roadmap/tasks.json`](docs/roadmap/tasks.json) and described in the [roadmap](docs/roadmap/roadmap.md).

- Choose a task with `status: planned` whose **blocking** dependencies are all `done`. Optional dependencies
  never block.
- Comment on (or open) a GitHub issue referencing the task id (`BARC-NNN`) to avoid duplicate work.
- If a task turns out to be too large or wrongly specified, propose a split or amendment in the issue before
  implementing. Never change a task's acceptance criteria silently in the implementing pull request.
- New work not covered by a task needs a task file first (copy the structure of an existing one; ids are never
  reused).

## Workflow

1. Fork the repository (external contributors) or create a branch (maintainers): `<type>/<short-topic>`,
   e.g. `feat/barc-011-glob-matcher`, `fix/config-duplicate-keys`, `docs/threat-model`.
2. Keep pull requests focused: one task, or one fix. Large refactorings need prior agreement.
3. Make sure the full local check passes:

   ```bash
   dotnet restore Barc.slnx --locked-mode
   ```

   ```bash
   dotnet format Barc.slnx --verify-no-changes --no-restore
   ```

   ```bash
   dotnet build Barc.slnx -c Release --no-restore
   ```

   ```bash
   dotnet test --solution Barc.slnx -c Release --no-build
   ```

4. Update documentation in the same pull request. Documentation must distinguish implemented behavior from
   planned behavior; never describe a planned feature as available.
5. Update the task file's `status`, [`docs/roadmap/tasks.json`](docs/roadmap/tasks.json) and
   [`IMPLEMENTATION_STATUS.md`](IMPLEMENTATION_STATUS.md) when a task is completed. The repository consistency
   tests verify that the index and task files agree.
6. Add an entry under `[Unreleased]` in [`CHANGELOG.md`](CHANGELOG.md) for user-visible changes.

## Commit messages

- Imperative mood, ≤ 72-character subject, blank line, then a body explaining *why*.
- Reference the task: `Refs: BARC-011` (or `Closes #<issue>`).
- One logical change per commit where practical; do not mix formatting churn with behavior changes.
- AI-assisted commits follow the [AI contribution policy](docs/governance/ai-contribution-policy.md),
  including `Co-Authored-By` disclosure.

## Review

- Every pull request needs at least one maintainer approval; changes to security-relevant areas
  (configuration validation, task lifecycle, policy, budget, sandbox, credentials, workflows) need two, one of
  them from a maintainer familiar with the [threat model](docs/security/threat-model.md).
- Reviewers check: tests cover the acceptance criteria, failure paths are fail-closed, no secrets or personal
  data, no placeholder implementations, documentation accuracy.
- The author of a change — human or AI — cannot approve it.

## Architecture decisions

Write an ADR in [`docs/decisions/`](docs/decisions/README.md) when a change constrains more than one
component, affects security or compatibility, adds a runtime dependency, or would be expensive to reverse
([ADR-0001](docs/decisions/0001-record-architecture-decisions.md)). A pull request that contradicts an accepted
ADR must include a superseding ADR.

## Adding dependencies

Dependencies are attack surface ([ADR-0004](docs/decisions/0004-dependency-and-supply-chain-policy.md)).

- Prefer the .NET base class library. A new package needs a justification in the pull request and a comment
  next to its `PackageVersion` in `Directory.Packages.props`.
- Evaluate: maintenance activity, license compatibility with Apache-2.0, transitive dependencies, known
  vulnerabilities, whether the needed functionality is small enough to write.
- `Barc.Core` must not reference any package.
- Commit the updated `packages.lock.json` files; CI restores in locked mode.
- New GitHub Actions must be pinned to a full commit SHA with the version in a trailing comment.

## Reporting security issues

Do **not** open public issues for vulnerabilities. Follow [`SECURITY.md`](SECURITY.md).

## AI-assisted contributions

AI-assisted contributions are welcome under the same quality bar and with human accountability. See the
[AI contribution policy](docs/governance/ai-contribution-policy.md).

## License

By contributing you agree that your contributions are licensed under the [Apache License 2.0](LICENSE).
