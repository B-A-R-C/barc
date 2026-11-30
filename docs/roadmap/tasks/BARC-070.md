---
id: BARC-070
title: "Controller-runner protocol and unprivileged sandbox runner"
milestone: M7
priority: critical
status: planned
dependencies: [BARC-028, BARC-031]
optional_dependencies: []
complexity: large
risk: high
---

# BARC-070: Controller-runner protocol and unprivileged sandbox runner

Milestone: [M7 — Secure Execution and Validation](../roadmap.md#m7)

## Problem statement

ADR-0002 requires that all untrusted execution (repository build scripts, tests, package install hooks and
AI-proposed tool calls) happens outside the trusted controller process. Today no runner exists, and no protocol
defines what the controller may ask of it or how results come back. Without a narrow, versioned protocol, every
later execution feature (commands, file edits, validation) would invent its own channel and the trust boundary
would erode.

## Objective

Create the `barc-runner` executable and a versioned controller–runner protocol that lets the controller drive an
unprivileged runner over standard input/output, with no secrets, no shared state store and strictly bounded
messages. This task delivers the protocol and a *local process* transport for tests; container isolation is
[BARC-071](BARC-071.md).

## Detailed implementation requirements

1. Create `src/Barc.Runner` (executable `barc-runner`) referencing only `Barc.Core`; it must not reference
   `Barc.Configuration`, provider, persistence or integration assemblies (enforced by an architecture test).
2. Define the protocol in `Barc.Core.Execution.Protocol`: newline-delimited JSON (one message per line, UTF-8),
   each message `{ "protocol_version": 1, "id": "<request id>", "type": "<message type>", "payload": {…} }`.
3. Request types for this task: `hello` (version negotiation), `read_file`, `write_file`, `list_directory`,
   `stat`, `shutdown`. Command execution messages are added by [BARC-073](BARC-073.md); reserve the type names.
4. Response types: `result` (correlated by `id`) and `error` with a stable error code
   (`path_outside_workspace`, `not_found`, `too_large`, `unsupported`, `protocol_violation`, `internal`).
5. Hard limits: maximum message size 4 MiB; maximum file payload 2 MiB (base64) per message; maximum in-flight
   requests 1 (strict request/response); unknown fields and unknown message types are `protocol_violation`.
6. All paths in requests are workspace-relative POSIX paths; the runner resolves them against a workspace root
   passed at start-up and rejects `..`, absolute paths, NUL, and any path whose resolved real path (after symlink
   resolution) leaves the workspace.
7. The runner starts with an explicit environment allowlist (`PATH`, `HOME`, `LANG`, `TMPDIR`); the controller
   launches it with a cleared environment so no controller secret is inherited.
8. The runner writes nothing to stdout except protocol messages; its own logs go to stderr, bounded to 1 MiB per
   session and treated as untrusted data by the controller.
9. Controller side: `IRunnerSession` port in `Barc.Core.Execution` with an implementation `ProcessRunnerSession`
   (spawns `barc-runner` as a child process) that enforces the same limits on responses and kills the runner on
   any protocol violation.
10. Every request/response pair is logged (type, id, duration, result code — never file contents) via the
    telemetry conventions of [BARC-028](BARC-028.md).

## Relevant components

- New: `src/Barc.Runner/` (executable), `tests/Barc.Runner.Tests/`.
- `Barc.Core.Execution` (new namespace): `IRunnerSession`, protocol records, error codes.
- `Barc.Cli` composition (controller side transport).

## Proposed approach

Model messages as sealed records with a source-generated `JsonSerializerContext` (no reflection, strict
`UnmappedMemberHandling.Disallow`). Read stdin with a bounded line reader that fails fast on oversized lines.
Implement path resolution in one shared helper (`WorkspacePath.Resolve`) used by both runner and tests, using
`File.ResolveLinkTarget` / real-path checks after every component. Keep the protocol synchronous and strictly
ordered to avoid concurrency bugs; parallelism, if ever needed, comes from multiple runners.

## Expected artifacts

- `src/Barc.Runner/Barc.Runner.csproj`, `Program.cs`, request handlers.
- `src/Barc.Core/Execution/Protocol/*.cs` (messages, error codes, limits), `IRunnerSession.cs`.
- `ProcessRunnerSession` (controller transport) and protocol documentation in `docs/architecture/agent-execution.md`.
- JSON Schema `schemas/barc-runner-protocol.v1.schema.json`.

## Acceptance criteria

- [ ] `barc-runner` builds on Linux, Windows and macOS and answers `hello` with protocol version 1.
- [ ] `Barc.Runner` has no reference to configuration, provider, persistence or integration assemblies (architecture test).
- [ ] Requests with paths escaping the workspace (via `..`, absolute paths or symlinks) return `path_outside_workspace` and touch nothing.
- [ ] Messages above 4 MiB, unknown types and unknown fields cause `protocol_violation` and the controller terminates the runner.
- [ ] The runner process environment contains only allowlisted variables (verified by a test that sets a fake secret in the controller environment).
- [ ] Protocol schema file validates every message produced in the test suite.

## Required tests

- Round-trip tests for every message type against a temporary workspace.
- Path escape tests: `../x`, `/etc/passwd`, `C:/x`, symlink to outside, symlinked parent directory, NUL byte.
- Limit tests: oversized line, oversized file, truncated JSON, interleaved garbage on stdout.
- Environment isolation test: controller sets `BARC_TEST_SECRET`; runner `stat`/`hello` diagnostics prove it is absent.
- Controller kills the runner after a protocol violation and reports a typed failure.

## Security considerations

The runner is the first component that touches untrusted content with write access. Treat every response as
hostile: the controller validates size, schema and correlation id of each response and never deserializes into
polymorphic types. Symlink races (TOCTOU) are mitigated by resolving and checking immediately before each
operation and by opening files with no-follow semantics where the platform supports it; residual risk is
documented and closed by container isolation in [BARC-071](BARC-071.md).

## Documentation updates

- `docs/architecture/agent-execution.md` — protocol section and sequence diagram.
- `docs/security/threat-model.md` — controller/runner trust boundary entry.
- `docs/development/project-structure.md` — new assembly.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-028](BARC-028.md) — Telemetry conventions: activities, metrics, log event ids and redaction
  - [BARC-031](BARC-031.md) — Read-only repository workspace: snapshot at commit, path policy and access limits
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
- The protocol version and limits are documented and covered by the protocol JSON Schema.
- An architecture test prevents future references from `Barc.Runner` to privileged assemblies.
