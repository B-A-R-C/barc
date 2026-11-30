---
id: BARC-073
title: "Command execution: argv only, allowlist, timeouts, process-tree termination, output limits"
milestone: M7
priority: critical
status: planned
dependencies: [BARC-011, BARC-070]
optional_dependencies: []
complexity: medium
risk: high
---

# BARC-073: Command execution: argv only, allowlist, timeouts, process-tree termination, output limits

Milestone: [M7 — Secure Execution and Validation](../roadmap.md#m7)

## Problem statement

Validation and agent tools must run repository commands (`dotnet test`, `npm test`). Shell strings, unbounded
output, missing timeouts and orphaned child processes are classic sources of injection, hangs and resource
exhaustion. Configuration already models commands as argument vectors (ADR-0005); nothing executes them yet.

## Objective

Implement command execution inside the runner: only commands defined in effective policy, as argument vectors,
with timeouts, output limits, controlled environment and reliable termination of the whole process tree on
Linux, macOS and Windows.

## Detailed implementation requirements

1. Add protocol messages `run_command` / `command_result` to the BARC-070 protocol: `command` is a *name*
   resolved by the controller against effective policy ([BARC-014](BARC-014.md)); the runner receives the
   resolved argv, working directory, timeout and output limits, never free-form text from a model.
2. Execute with `UseShellExecute = false` and `ArgumentList` (no string concatenation); reject argv elements with
   NUL or line breaks (mirrors configuration validation).
3. Executable resolution: absolute path resolution against the sandbox `PATH` only; reject paths that resolve
   inside the workspace unless policy marks the command `allow_workspace_executable` (e.g. `./gradlew`).
4. Environment: start from the runner allowlist; add only command-specific non-secret variables from policy.
5. Timeouts: per-command timeout from configuration (capped by central policy); on timeout send graceful
   termination, wait 5 s, then force-kill the tree.
6. Process-tree termination: Linux — start the command in a new process group/session and kill the group, and
   inside containers rely on the container's PID namespace as backstop; macOS — process group kill; Windows —
   assign the process to a Job Object with `KILL_ON_JOB_CLOSE`. Use `Process.Kill(entireProcessTree: true)` as an
   additional layer, not the only one.
7. Output: capture stdout/stderr separately, each truncated at a configurable limit (default 1 MiB) with a
   truncation marker and total byte count; decode as UTF-8 with replacement.
8. Result: exit code, signal (if any), duration, truncated flags, `timed_out`, `killed`, resource-limit flag.
9. A command allowlist check happens in the controller *and* the runner refuses `run_command` if the argv hash
   does not match the policy-signed request (HMAC with a per-session key) to prevent a compromised controller
   path from sending arbitrary commands via a model-influenced code path.

## Relevant components

- `Barc.Runner` command executor; `Barc.Core.Execution.Protocol` messages.
- Path matcher ([BARC-011](BARC-011.md)) for working-directory checks.

## Proposed approach

Implement a `ProcessTree` abstraction with three platform implementations selected at runtime; keep all
platform-specific code behind it and test each in the CI matrix. Use a fake "spawner" test program
(`tests/Fixtures/Spawner`) that forks grandchildren and ignores SIGTERM to prove tree termination.

## Expected artifacts

- `CommandExecutor`, `ProcessTree` (Linux/macOS/Windows), protocol additions, test fixture program.

## Acceptance criteria

- [ ] Only commands present in effective policy can be executed; an unknown name is rejected by the controller before reaching the runner.
- [ ] A command that spawns grandchildren and ignores SIGTERM leaves no surviving process after timeout on all three OSes.
- [ ] Output beyond the limit is truncated and reported with the true byte count.
- [ ] Arguments containing spaces, quotes, `;`, `&&`, `$()` are passed literally (verified by an echo fixture).
- [ ] Environment of the command contains no variable outside the allowlist plus policy-defined variables.

## Required tests

- Literal argument passing fixture; timeout with grandchild processes (per OS); output flood; non-zero exit;
  missing executable; executable inside workspace rejected unless allowed; HMAC mismatch rejected.

## Security considerations

Commands still run untrusted code (the repository's build); isolation comes from the sandbox, not from the
executor. The executor's job is to prevent *injection* (no shell), *escalation of scope* (allowlist) and
*resource exhaustion* (limits, tree kill). Never log full output at Information level; outputs are untrusted
and may contain prompt-injection payloads, so they are passed to models only through
[BARC-057](BARC-057.md)'s delimited untrusted blocks.

## Documentation updates

- `docs/architecture/agent-execution.md` — command execution section.
- `docs/operations/configuration-reference.md` — clarify `commands.*` runtime semantics (timeouts, output limits).
- `docs/security/threat-model.md` — command injection and resource exhaustion controls.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-011](BARC-011.md) — Glob path matcher with specified, tested semantics
  - [BARC-070](BARC-070.md) — Controller-runner protocol and unprivileged sandbox runner
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
- Process-tree termination tests pass in the Linux, Windows and macOS CI jobs.
