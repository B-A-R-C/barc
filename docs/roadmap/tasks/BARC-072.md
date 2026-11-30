---
id: BARC-072
title: "Ephemeral workspace lifecycle: clone at commit, quotas, guaranteed cleanup"
milestone: M7
priority: high
status: planned
dependencies: [BARC-026, BARC-070]
optional_dependencies: []
complexity: medium
risk: medium
---

# BARC-072: Ephemeral workspace lifecycle: clone at commit, quotas, guaranteed cleanup

Milestone: [M7 — Secure Execution and Validation](../roadmap.md#m7)

## Problem statement

Execution needs a fresh copy of the repository at the exact commit that was analyzed and planned
([BARC-026](BARC-026.md)). Reusing working copies leaks state between tasks; unbounded checkouts can exhaust disk;
leftover workspaces can leak repository content on shared machines.

## Objective

Provide an ephemeral workspace manager that creates an isolated working copy at a given commit, enforces disk
quotas, hands it to the sandbox backend, and guarantees deletion on success, failure, cancellation and crash
recovery.

## Detailed implementation requirements

1. `IWorkspaceManager.CreateAsync(RepositorySnapshot, WorkspaceOptions)` returns an `EphemeralWorkspace`
   (`IAsyncDisposable`) with a unique directory under a BARC-owned root (`$XDG_RUNTIME_DIR` / temp, configurable
   by central policy), created with owner-only permissions (0700 on Unix).
2. Population: `git worktree add --detach <sha>` from a controller-side mirror, or `git clone --no-checkout` +
   `checkout <sha>` when no mirror exists; always invoked as argument vectors with `GIT_CONFIG_NOSYSTEM=1`,
   `GIT_TERMINAL_PROMPT=0`, hooks disabled (`core.hooksPath=/dev/null`), and `protocol.file.allow=never` for
   submodules. Submodules are not initialized unless central policy allows it.
3. Verify after checkout that `HEAD` equals the snapshot SHA and that the configuration hash matches the snapshot;
   otherwise fail with `stale_snapshot`.
4. Remove the `.git` directory's credentials: the workspace has no remote URL with credentials and no
   credential helper configuration.
5. Disk quota: abort if the checkout exceeds `workspace.max_bytes` (policy), measured after checkout and
   re-checked after each validation step.
6. Cleanup: delete on dispose (handling read-only files and long paths on Windows); a start-up sweeper deletes
   workspaces older than the run timeout whose owning run is not active in the step journal ([BARC-025](BARC-025.md)).
7. Expose a `BaselineHash` (tree hash) so change-set extraction ([BARC-075](BARC-075.md)) can diff against it.

## Relevant components

- `Barc.Core.Execution` (`IWorkspaceManager`, `EphemeralWorkspace`, `WorkspaceOptions`).
- Git process invocation helper (shared with [BARC-031](BARC-031.md) read-only workspace).

## Proposed approach

Use the git CLI rather than a managed git library to keep dependencies minimal and behavior identical to what
maintainers use; wrap invocation in one hardened helper that sets the environment above and parses porcelain
output. Track every created workspace in the step journal so crash recovery can find it.

## Expected artifacts

- `GitWorkspaceManager`, `EphemeralWorkspace`, `WorkspaceSweeper`.
- Tests in `tests/Barc.Core.Tests/Execution/` (or the assembly chosen in BARC-070).

## Acceptance criteria

- [ ] A workspace contains exactly the tree of the requested commit (verified by comparing `git ls-tree`).
- [ ] Repository hooks (`.git/hooks`, `core.hooksPath` set in repository config) do not execute during population.
- [ ] Workspaces are deleted after success, exception and cancellation; a killed process's workspace is removed by the sweeper on next start.
- [ ] Exceeding the disk quota fails the task with a typed `quota_exceeded` error.
- [ ] Workspace directories are not readable by other users on Unix.

## Required tests

- Create/dispose round trip; HEAD mismatch detection; hook non-execution test with a malicious hook script.
- Quota test with a large generated file; Windows long path and read-only file deletion test (CI matrix).
- Sweeper test with an orphaned directory and journal entry.

## Security considerations

Git itself is an attack surface: repository-local config can define hooks, filters (`filter.*.smudge`),
`core.fsmonitor` and `core.sshCommand` that execute code. Population must override these (`-c core.fsmonitor=false`,
no filters configured on the controller side, hooks disabled) because it runs in the trusted controller. Prefer
populating inside the sandbox when possible; record the choice in the threat model.

## Documentation updates

- `docs/architecture/agent-execution.md` — workspace lifecycle diagram.
- `docs/security/threat-model.md` — git configuration attack surface.
- `docs/operations/troubleshooting.md` — stale snapshot and quota errors.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-026](BARC-026.md) — Repository snapshot identity and staleness detection
  - [BARC-070](BARC-070.md) — Controller-runner protocol and unprivileged sandbox runner
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
- Git hardening flags are centralized in one helper and covered by a test with a malicious repository configuration.
