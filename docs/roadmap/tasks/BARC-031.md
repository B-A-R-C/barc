---
id: BARC-031
title: "Read-only repository workspace: snapshot at commit, path policy and access limits"
milestone: M3
priority: critical
status: planned
dependencies: [BARC-011, BARC-026]
optional_dependencies: []
complexity: medium
risk: high
---

# BARC-031: Read-only repository workspace: snapshot at commit, path policy and access limits

Milestone: [M3 — Repository Analysis](../roadmap.md#m3)

## Problem statement

Analysis must read repository content at a specific commit, without executing anything, without following
symlinks out of the repository, and within resource limits. Direct `File.*` access scattered across analyzers
would make path traversal and resource exhaustion likely.

## Objective

Provide a read-only workspace abstraction that is the only way analysis code reads repository content.

## Detailed implementation requirements

1. `IRepositoryWorkspace` (Core port): `Snapshot`, `EnumerateFiles(PathPatternSet scope)`,
   `OpenRead(RepositoryPath)`, `ReadAllTextAsync(RepositoryPath, maxBytes)`, `GetFileInfo(RepositoryPath)`.
2. Implementation `GitWorktreeWorkspace`: creates a detached, read-only checkout of the snapshot commit via
   `git worktree add --detach` (argv execution, no shell, `GIT_CONFIG_NOSYSTEM=1`, hooks disabled with
   `-c core.hooksPath=/dev/null`, no submodule recursion, no LFS smudge) in a temp directory owned by BARC; or
   operates on an existing clean checkout when `HEAD` equals the snapshot commit and `--workspace` is passed.
3. Path safety: every access goes through `RepositoryPath` ([BARC-011](BARC-011.md)); symlinks are never followed
   (reported as entries of kind `Symlink`); resolved real paths must stay under the workspace root (defense in depth);
   special files (FIFOs, devices) are skipped.
4. Limits (from effective policy, with defaults): max files enumerated (200,000), max single file read (2 MiB),
   max total bytes read per run (512 MiB); exceeding a limit yields a structured `WorkspaceLimitExceeded` result,
   not an exception crash.
5. Scope: `repository.include/exclude` applied; protected paths remain readable (analysis may read `.github/**`)
   but are flagged as protected.
6. Cleanup: worktrees removed in `DisposeAsync`, and a startup sweep removes stale BARC worktrees.

## Relevant components

- `Barc.Core.Repositories` (port), new `Barc.Core.Repositories.Git` namespace or `src/Barc.Workspace/` if a
  dependency appears (none expected), [BARC-026](BARC-026.md) snapshot types.

## Proposed approach

Use the `git` CLI (documented prerequisite) via a minimal `ProcessRunner` (argv-only, timeout, output cap) rather
than a libgit2 binding, to avoid native dependencies. This runner is controller-side but only ever invokes `git`
with fixed arguments.

## Expected artifacts

- Port, implementation, `ProcessRunner` (internal, git-only), tests creating temporary git repositories.

## Acceptance criteria

- [ ] Analysis code has no way to read outside the workspace (attempts with `..`, absolute paths and symlinks fail).
- [ ] Git hooks, filters (`.gitattributes` smudge/clean), and submodules are not executed (test repo with a
      malicious hook and filter config proves it).
- [ ] Limits produce structured results and the run continues with partial inventory flagged.
- [ ] Worktrees are removed after use, including after exceptions.
- [ ] Works on Linux, macOS and Windows CI.

## Required tests

- Temporary repository fixtures: symlink escape, hook, filter driver, huge file, many files, binary file.
- Cleanup-on-exception test; stale-worktree sweep test.

## Security considerations

Checkout is the first contact with untrusted content: git configuration from the repository (`.gitattributes`
filters, hooks, `core.fsmonitor`) can execute code. Disable all of it explicitly and document the git version
assumptions. Controller-side reading must never execute repository code (ADR-0002).

## Documentation updates

- `docs/architecture/agent-execution.md` (workspace), `docs/security/threat-model.md` (checkout controls),
  `docs/development/getting-started.md` (git prerequisite).

## Dependencies

- **Blocking** (must be done first):
  - [BARC-011](BARC-011.md) — Glob path matcher with specified, tested semantics
  - [BARC-026](BARC-026.md) — Repository snapshot identity and staleness detection
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
- The malicious-repository fixture is added to the shared test fixtures for reuse by BARC-072 and BARC-103.
