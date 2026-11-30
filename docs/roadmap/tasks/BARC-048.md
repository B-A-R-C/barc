---
id: BARC-048
title: "Budget-exhaustion defenses: per-trigger quotas and event rate limiting"
milestone: M4
priority: high
status: planned
dependencies: [BARC-044]
optional_dependencies: []
complexity: medium
risk: medium
---

# BARC-048: Budget-exhaustion defenses: per-trigger quotas and event rate limiting

Milestone: [M4 — Budget and Cost Accounting](../roadmap.md#m4)

## Problem statement

Anyone who can trigger BARC (open issues, push commits, label PRs, cause CI failures) could make it spend money
repeatedly — a budget exhaustion attack. Per-period limits cap the damage but would still starve legitimate work.

## Objective

Bound the spend and run frequency attributable to each trigger source so that untrusted event sources cannot
consume the budget meant for other work.

## Detailed implementation requirements

1. Classify every run by trigger (`manual`, `schedule`, `event:<type>`) and, for events, by originating actor
   and target (issue/PR/commit).
2. Central policy defines per-trigger quotas: max runs per hour/day, max spend per day per trigger type, max
   spend per originating actor per day.
3. Quotas are additional budget scopes ([BARC-044](BARC-044.md)) so they are enforced atomically by the ledger.
4. Event rate limiting: repeated events for the same target within a cooldown collapse into one run
   (debounce), recorded as `coalesced`.
5. Defaults are conservative: event-triggered runs disabled unless both repository configuration and central
   policy enable them; actors without write permission cannot trigger spend (actual permission check is an
   integration concern, [BARC-088](BARC-088.md); this task defines the policy hook).
6. Quota denials are reported, not retried in a loop.

## Relevant components

- `src/Barc.Core/Budget/TriggerQuota.cs`, `RunClassification.cs`.
- Central policy model (extends [BARC-013](BARC-013.md)).

## Proposed approach

Reuse ledger scopes rather than a separate rate limiter so that all spend decisions remain in one transactional
place. Debounce state is stored in the state store keyed by trigger target.

## Expected artifacts

- Quota model, policy validation, scope derivation, tests.

## Acceptance criteria

- [ ] 50 simulated events from one actor within an hour yield at most the configured number of runs; the rest are
      denied or coalesced with recorded reasons.
- [ ] Spend by one trigger type cannot exceed its quota even when the daily limit has room.
- [ ] Without explicit enablement in both layers, event triggers produce no spend.

## Required tests

- Quota exhaustion per actor and per trigger type; debounce coalescing; defaults.

## Security considerations

Directly mitigates the "budget exhaustion" threat in `docs/security/threat-model.md`. Actor identity must come
from verified platform data, never from event text.

## Documentation updates

- `docs/security/threat-model.md` — budget exhaustion mitigations.
- `docs/architecture/budget.md` — trigger quotas.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-044](BARC-044.md) — Hierarchical budget scopes and period accounting
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.

