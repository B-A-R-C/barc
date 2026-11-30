# Architecture Decision Records

Significant architectural decisions are recorded here as ADRs ([ADR-0001](0001-record-architecture-decisions.md)).
An ADR is immutable once **Accepted**; a later ADR may supersede it. **Proposed** ADRs describe a direction
that still needs maintainer confirmation and are listed in [`IMPLEMENTATION_STATUS.md`](../../IMPLEMENTATION_STATUS.md)
under *Unresolved decisions*.

| ADR | Title | Status |
|---|---|---|
| [0001](0001-record-architecture-decisions.md) | Record architecture decisions | Accepted |
| [0002](0002-modular-monolith-with-isolated-runner.md) | Modular monolith with an isolated, unprivileged sandbox runner | Accepted |
| [0003](0003-dotnet-platform-and-assembly-layout.md) | .NET 11 platform and a minimal assembly layout | Accepted |
| [0004](0004-dependency-and-supply-chain-policy.md) | Dependency and supply-chain policy | Accepted |
| [0005](0005-repository-configuration-format.md) | Repository configuration format, location and evolution | Accepted |
| [0006](0006-central-policy-precedence.md) | Central policy precedence: repository configuration can only narrow | Accepted |
| [0007](0007-provider-integration-taxonomy.md) | Provider integration taxonomy; direct APIs with a BARC-owned tool loop first | Accepted |
| [0008](0008-cli-framework-and-output-contract.md) | CLI framework and output contract | Accepted |
| [0009](0009-logging-telemetry-and-composition.md) | Logging, telemetry and composition without a DI container at bootstrap | Accepted |
| [0010](0010-task-lifecycle-state-machine.md) | Explicit task lifecycle state machine with actor separation | Accepted |
| [0011](0011-fail-closed-budget-enforcement.md) | Fail-closed budget enforcement with reservations | Accepted |
| [0012](0012-no-automatic-merge.md) | No automatic merging | Accepted |
| [0013](0013-github-authentication-and-privilege-split.md) | GitHub App authentication and a two-job privilege split | Accepted |
| [0014](0014-persistence-strategy.md) | Persistence: embedded SQLite state store, reconcilable from the platform | Proposed |
| [0015](0015-independent-review-integration.md) | Review integration as an independent port; producers never approve their own work | Accepted |
| [0016](0016-test-framework.md) | xUnit v3 on Microsoft.Testing.Platform | Accepted |
| [0017](0017-protect-git-control-files-at-any-depth.md) | Protect git control files at any depth (amends 0006) | Accepted |

## Template

```markdown
# ADR-NNNN: Title

- Status: Proposed | Accepted | Superseded by ADR-NNNN
- Date: YYYY-MM-DD

## Context
## Decision
## Consequences
## Alternatives considered
```
