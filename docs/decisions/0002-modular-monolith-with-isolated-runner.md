# ADR-0002: Modular monolith with an isolated, unprivileged sandbox runner

- Status: Accepted
- Date: 2026-11-30

## Context

BARC must analyze repositories, call AI providers, execute builds and tests of untrusted code, and publish
changes. The initial users run it from CI (GitHub Actions) or a developer machine. There is no demonstrated
need for horizontal scaling, independent deployment of components, or multi-tenant service operation.

At the same time, the system has one hard security boundary that cannot be expressed with namespaces: code
from the repository (build scripts, tests, package install hooks) and AI-generated changes must run without
access to provider credentials, platform write tokens or BARC's policy.

## Decision

1. Build BARC as a **modular monolith**: one controller process (`barc`) with explicit module boundaries
   enforced by namespaces, assembly references and architecture tests.
2. Run all untrusted execution in a **separate, unprivileged sandbox runner** (a process inside an isolated
   environment such as a rootless container) that the controller drives over a narrow protocol. The runner
   never receives secrets, cannot reach the controller's state store, and has no network access unless central
   policy grants it for a specific command.
3. Introduce no microservices, message brokers, distributed databases or external schedulers until a
   documented requirement justifies them (a new ADR).

```mermaid
flowchart LR
  subgraph Trusted["Trusted: BARC controller (holds credentials and policy)"]
    C[barc controller]
  end
  subgraph Untrusted["Untrusted: sandbox (no secrets, no network by default)"]
    R[sandbox runner] --> W[(ephemeral workspace)]
  end
  C -- "commands, files (narrow protocol)" --> R
  R -- "results, diffs (validated by controller)" --> C
```

## Consequences

- Simple to build, test, debug and deploy; a single binary for CI and local use.
- The trust boundary is a process/container boundary, which is enforceable and auditable, rather than a
  convention inside one process.
- Scaling beyond one repository at a time is achieved by running more controller instances, coordinated through
  the state store and repository locks (task BARC-092), not by distributing the controller.

## Alternatives considered

- **Microservices** (discovery, planning, execution services): operational burden with no current benefit.
- **Single process without a runner boundary:** untrusted build scripts could read credentials from the
  process environment or memory; rejected as incompatible with the threat model.
- **Hosted-CI isolation alone:** a CI job is not a sandbox; anything in the job can read the job's secrets.
