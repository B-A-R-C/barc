# ADR-0015: Review integration as an independent port; producers never approve their own work

- Status: Accepted
- Date: 2026-11-30

## Context

BARC may integrate with HAIRS (Human <> AI Review System), platform reviews (GitHub reviews, CODEOWNERS, branch
protection) or enterprise approval systems. Each must remain optional, and BARC must work without any of them.

## Decision

1. Define a **review gateway port** (BARC-098): submit a review request (change set reference, plan, evidence,
   validation results, risk assessment, cost) and receive decisions (`approved`, `changes-requested`,
   `rejected`, `pending`) with reviewer identity, reviewer kind (human/AI/system) and an independence statement.
2. **Independence rules** enforced by BARC: a decision by the same agent session, model configuration or
   provider account that produced the change never counts as approval; AI reviews are advisory unless central
   policy explicitly allows them to satisfy a requirement for low-risk changes; high and critical risk always
   require a human approval.
3. Adapters: GitHub reviews (BARC-099), signed webhook (BARC-100), HAIRS (BARC-101). BARC depends only on a
   published contract, never on HAIRS code; HAIRS never depends on BARC.

## Consequences

- HAIRS and BARC can evolve independently; the HAIRS contract is specified jointly when HAIRS publishes its API.

## Alternatives considered

- **Embedding review logic in BARC:** couples the projects and invites self-approval.
