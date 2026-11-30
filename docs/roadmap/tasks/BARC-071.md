---
id: BARC-071
title: "Container sandbox backend: rootless, no network by default, resource limits"
milestone: M7
priority: critical
status: planned
dependencies: [BARC-070]
optional_dependencies: []
complexity: large
risk: high
---

# BARC-071: Container sandbox backend: rootless, no network by default, resource limits

Milestone: [M7 — Secure Execution and Validation](../roadmap.md#m7)

## Problem statement

A separate process (BARC-070) does not isolate untrusted code: on the same host it can read the user's files,
use the network, exhaust resources or attack the controller. Hosted CI runners are not sandboxes either
(ADR-0002). BARC needs an isolation backend that makes the runner genuinely unprivileged.

## Objective

Implement a container sandbox backend that starts `barc-runner` inside a rootless OCI container (Docker in
rootless mode or Podman) with no network, a read-only root filesystem, resource limits and only the ephemeral
workspace mounted, and refuse to run untrusted code when such isolation is unavailable unless central policy
explicitly permits a documented weaker mode for local development.

## Detailed implementation requirements

1. Define `ISandboxBackend` in `Barc.Core.Execution` with `StartAsync(SandboxSpec, CancellationToken) -> IRunnerSession`
   and capability reporting (`IsolationLevel`: `container-rootless`, `container`, `process-only`).
2. Implement `ContainerSandboxBackend` that invokes the container CLI (`podman` or `docker`, detected and
   configured by central policy) with argument vectors only, never a shell.
3. Mandatory container flags (verify exact syntax against current Docker/Podman documentation):
   `--network none` (unless central policy grants a named network profile for a command), `--read-only`,
   `--tmpfs /tmp:rw,noexec,nosuid,size=<limit>`, `--cap-drop ALL`, `--security-opt no-new-privileges`, default
   seccomp profile (never `unconfined`), `--pids-limit`, `--memory` and `--memory-swap` equal, `--cpus`,
   `--user <non-root uid>:<gid>`, `--userns` remapping / rootless mode, `--ulimit nofile`, `--rm`.
4. Mounts: exactly one bind mount — the ephemeral workspace at `/workspace` (read-write) — plus the runner
   binary directory read-only. No Docker socket, no home directory, no SSH agent, no host `/proc` or `/sys` writes.
5. Environment: only the allowlist from BARC-070; no proxy or credential variables are passed.
6. Image: a pinned image reference by digest (`image@sha256:…`) supplied by central policy; tags are rejected.
7. Detect and refuse insecure daemons: warn and fail if the backend reports rootful mode while policy requires
   rootless; record the detected isolation level in the run report.
8. `process-only` backend (no container) is allowed only when central policy sets
   `sandbox.allow_process_isolation: true` and is labelled `isolation: degraded` in every report.
9. Lifecycle: container name derived from the run id; on cancellation or timeout, `kill` then `rm -f`; a reaper
   removes leftover BARC containers older than the run timeout at start-up.

## Relevant components

- `Barc.Core.Execution` (`ISandboxBackend`, `SandboxSpec`, `IsolationLevel`).
- New `Barc.Execution.Containers` namespace in `Barc.Runner` host assembly or a dedicated
  `Barc.Sandbox` assembly if container CLI handling grows (decide and record in ADR-0003 follow-up).
- Central policy model ([BARC-013](BARC-013.md)) for image digest, backend selection and limits.

## Proposed approach

Build the `docker run`/`podman run` argument vector from a typed `SandboxSpec` in one pure function so it can be
snapshot-tested without a container engine. Integration tests run only when an engine is available
(`BARC_SANDBOX_TESTS=1`) and are executed in a dedicated Linux CI job.

## Expected artifacts

- `ContainerSandboxBackend`, `ProcessSandboxBackend` (degraded), argument builder, engine detection.
- Reference runner image definition (`eng/sandbox/Containerfile`) based on a minimal pinned base image.
- CI job `sandbox-integration` (Linux) running the escape test suite.

## Acceptance criteria

- [ ] Generated argument vectors contain all mandatory flags; a unit test fails if any is removed.
- [ ] Inside the sandbox, outbound network connections fail (integration test opens a TCP connection to a public IP and to the host gateway).
- [ ] Writes outside `/workspace` and `/tmp` fail; the container runs as a non-root UID.
- [ ] A fork bomb and a memory hog are contained by pids/memory limits and reported as resource-limit failures.
- [ ] Image references without a digest are rejected.
- [ ] Without a container engine and without the explicit policy opt-in, execution is refused with exit code 4 and a clear message.

## Required tests

- Snapshot tests of the argument builder for Docker and Podman.
- Integration (engine required): network denial, read-only root, uid check, `/proc/self/status` capabilities empty,
  pids limit, memory limit, timeout kill and container removal, no Docker socket present.
- Policy tests: degraded mode requires opt-in and is flagged in the report.

## Security considerations

Container escapes are the residual risk; mitigate with rootless engines, no capabilities, default seccomp,
no-new-privileges and pinned images updated by Dependabot-like review. Never mount the container engine socket.
Never pass the controller's environment. Document that hosted CI runners still share the job's secrets with the
runner *host*, which is why secrets must not be present in the job that runs the sandbox (ADR-0013).

## Documentation updates

- `docs/architecture/agent-execution.md` — isolation levels and container profile.
- `docs/security/threat-model.md` — sandbox controls and residual risks.
- `docs/operations/deployment.md` — engine prerequisites (rootless Podman/Docker) and image pinning.
- `docs/operations/troubleshooting.md` — "sandbox unavailable" errors.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-070](BARC-070.md) — Controller-runner protocol and unprivileged sandbox runner
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
- The sandbox escape integration suite runs in CI on Linux and passes.
- The detected isolation level appears in run reports.
