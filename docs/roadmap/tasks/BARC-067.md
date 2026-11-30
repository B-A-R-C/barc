---
id: BARC-067
title: "Authorization policy engine and human approval records"
milestone: M6
priority: critical
status: planned
dependencies: [BARC-014, BARC-064, BARC-066]
optional_dependencies: []
complexity: medium
risk: high
---

# BARC-067: Authorization policy engine and human approval records

Milestone: [M6 — Discovery and Planning](../roadmap.md#m6)

## Problem statement

The lifecycle already restricts who may authorize (ADR-0010), but there is no engine that decides when policy
may authorize, nor a record of human approvals that execution can verify.

## Objective

Implement the authorization policy engine and authorization records binding a decision to a plan version,
risk level, budget estimate and repository snapshot.

## Detailed implementation requirements

1. Policy authorization allowed only if: risk ≤ effective `auto_authorize_max` (≤ Medium by ceiling, never
   High/Critical); category allowed for auto-authorization in central policy; estimated cost within per-task
   limit; capabilities `execution` enabled in effective policy.
2. Otherwise the task awaits human approval: an approval request record is created; approval channels in M6 are
   CLI (`barc task approve <id> --plan-hash <h>`) for local operators; platform-based approval arrives with M8/M10.
3. `AuthorizationRecord`: task id, plan hash, snapshot commit, risk, cost estimate, actor (Human/Policy + id),
   policy rule id (for Policy), timestamp, expiry (default 7 days).
4. Before execution, verify: record exists, not expired, plan hash and risk unchanged, snapshot not stale beyond
   policy ([BARC-026](BARC-026.md)). Any mismatch ⇒ task back to `Planned`.
5. All decisions written to the audit log ([BARC-023](BARC-023.md)).

## Relevant components

- `src/Barc.Core/Planning/AuthorizationEngine.cs`, `AuthorizationRecord.cs`; CLI command.

## Proposed approach

Encode the policy as small, named rules so each decision cites the rule that allowed or denied it.

## Expected artifacts

- Engine, records, CLI approve/deny commands, tests.

## Acceptance criteria

- [ ] Policy never authorizes High/Critical (property test over all inputs).
- [ ] Changing the plan after approval invalidates the authorization.
- [ ] Expired authorization blocks execution.
- [ ] Every authorization cites actor and rule/approval.

## Required tests

- Rule matrix; invalidation cases; CLI approve with wrong plan hash fails.

## Security considerations

Central control separating discovery from execution. Human identity for CLI approval is the local OS user,
documented as weaker than platform identity; central policy may disable CLI approval.

## Documentation updates

- `docs/architecture/task-lifecycle.md` — authorization.
- `docs/reference/cli.md` — `barc task approve|deny`.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-014](BARC-014.md) — Effective policy computation: restrictive merge of central policy and repository configuration
  - [BARC-064](BARC-064.md) — Rule-based risk classifier (AI may raise, never lower, risk)
  - [BARC-066](BARC-066.md) — Planner: bounded implementation plans with validation strategy
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
- The authorization decision table is documented and matches the engine's named rules.
