# Agent lifecycle and execution architecture

> **Status:** Planned (M7). Nothing on this page is implemented in 0.1. The configuration keys that will govern
> execution (`capabilities.execution`, `paths.*`, `commands.*`, `validation.*`, `budget.execution.*`) are
> validated today and produce a `CFG0200` "not implemented" warning when execution is enabled.

Decisions: [ADR-0002](../decisions/0002-modular-monolith-with-isolated-runner.md) (runner boundary),
[ADR-0007](../decisions/0007-provider-integration-taxonomy.md) (BARC-owned tool loop).

## 1. Roles

| Role | Trust | Holds | Never holds |
|---|---|---|---|
| Controller (`barc`) | Trusted | Effective policy, provider credentials, platform tokens (publish job only), state store | Untrusted code execution |
| Sandbox runner (`barc-runner`) | Untrusted environment | Ephemeral workspace, command results | Any secret, network (unless granted per command), state store |
| Model | Untrusted advisor | Nothing; sees bounded context | Tools, credentials, policy |

## 2. Agent session lifecycle

```mermaid
stateDiagram-v2
  [*] --> Preparing : task Authorized
  Preparing --> Running : workspace ready, budget reserved
  Running --> Running : model turn → tool calls → policy check → runner
  Running --> Finalizing : model signals done / step limit / budget limit / timeout
  Running --> Aborted : policy violation, cancellation, budget exhausted
  Finalizing --> Completed : change set extracted
  Aborted --> [*]
  Completed --> [*]
```

1. **Preparing.** Create an ephemeral workspace at the authorized commit ([BARC-072](../roadmap/tasks/BARC-072.md));
   reserve the task budget; build the system prompt from the plan and policy summary.
2. **Running.** Each turn: send bounded context to the provider through the metered gateway
   ([BARC-056](../roadmap/tasks/BARC-056.md)); validate the response against the tool schema; check every tool
   call against policy; forward permitted calls to the runner; feed results (truncated, provenance-tagged) back.
3. **Limits.** Max turns, max tool calls, wall-clock (`budget.execution.task_timeout`), tokens and money; reaching
   any limit ends the session deterministically.
4. **Finalizing.** The controller — not the model — computes the change set from the workspace
   ([BARC-075](../roadmap/tasks/BARC-075.md)).
5. Sessions are not resumed across process restarts in the MVP; an interrupted attempt is recorded as failed and
   retried under retry policy. Provider-side session recovery may be used later where documented.

## 3. Tool surface (initial)

All tools operate on the workspace through the runner and are bounded:

| Tool | Behavior | Policy checks |
|---|---|---|
| `list_files`, `read_file`, `search` | Read workspace content | Analysis scope (`repository.include/exclude`), size caps, binary files excluded |
| `write_file`, `apply_edit` | Modify files | Path must be in effective writable paths and not protected or forbidden |
| `run_command` | Run a *named* command from `commands` | Only configured argument vectors; network only if command and central policy allow |
| `finish` | End the session with a summary | Summary is reported, never trusted as evidence |

There is deliberately no free-form shell tool. Additional tools are added only with a threat analysis.

## 4. Sandbox

The reference backend ([BARC-071](../roadmap/tasks/BARC-071.md)) is a rootless OCI container (Docker or Podman):

- no network by default (`--network none`); per-command network only through an allowlisting proxy granted by
  central policy;
- read-only root filesystem, writable workspace and `tmpfs` only; no host mounts other than the workspace;
- non-root user, user namespaces, default seccomp profile, no added capabilities, `no-new-privileges`;
- CPU, memory, PID and disk limits; wall-clock timeouts with process-tree termination
  ([BARC-073](../roadmap/tasks/BARC-073.md));
- environment variables are an explicit allowlist — no inherited CI environment;
- output size limits on stdout/stderr and files returned to the controller.

A hosted CI runner is **not** treated as a sandbox: the job's own secrets would be readable by any process in it.

## 5. Controller–runner protocol

Line-delimited JSON over the runner's stdio ([BARC-070](../roadmap/tasks/BARC-070.md)) with versioned message
types (`hello`, `read`, `write`, `run`, `result`, `error`, `shutdown`). The controller validates every response
(schema, sizes, paths) because a compromised workspace may control the runner process.

## 6. After execution

```mermaid
flowchart LR
  WS[(workspace)] --> D[Diff vs authorized commit]
  D --> PC{Policy check on actual diff<br/>paths, symlinks, modes,<br/>submodules, size, binaries}
  PC -- violation --> F[Failed: policy violation]
  PC -- ok --> SS{Secret scan<br/>BARC-079}
  SS -- hit --> F
  SS -- clean --> V[Validation pipeline<br/>BARC-076]
  V -- any required step fails --> F
  V -- all required pass --> P[Proposal ready for publish]
```

The diff is the only thing that leaves the sandbox as a candidate change. Policy is enforced on the diff, not on
what the agent said it did.
