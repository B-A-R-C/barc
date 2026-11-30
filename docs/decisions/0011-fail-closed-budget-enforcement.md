# ADR-0011: Fail-closed budget enforcement with reservations

- Status: Accepted
- Date: 2026-11-30

## Context

Autonomous agents can spend money quickly and unpredictably. Provider usage is reported after a request
completes; billing data arrives later still, if at all; prices change; promotional credit balances are usually
not available through documented APIs.

## Decision

1. Distinguish **estimated**, **reported** and **billed** cost (`CostKind`). Reports always state which kind a
   figure is. Credit balances are never claimed unless obtained from a documented, verified integration.
2. **Reserve before spend:** before every provider call the gateway reserves the worst-case cost of the request
   (input tokens + maximum output tokens × price) against every applicable scope (task, run, day, month,
   provider, repository, organization). If any reservation fails, the call is not made.
3. After the call the reservation is **committed** with reported usage, and the unused remainder released.
   Ledger entries are append-only.
4. **Unknown cost means no spend:** if no price is known for a model, or usage cannot be bounded (e.g. a request
   without a maximum output size), the call is refused.
5. Prices come from an operator-supplied, effective-dated price table (BARC-042), never from code.
6. BARC never creates work to consume budget or expiring credits. Credit-aware scheduling may only reorder work
   that already passed the normal value and authorization thresholds (BARC-094).

## Consequences

- Conservative: some legitimate work is refused when prices are missing or limits are tight.
- Budget limits hold even under concurrency and crashes (reservations are persisted).

## Alternatives considered

- **Post-hoc accounting only:** overspend is discovered after it happened.
- **Token limits only:** do not translate into money across models with different prices.
