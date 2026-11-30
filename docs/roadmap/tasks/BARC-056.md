---
id: BARC-056
title: "Metered provider gateway: budget reservation around every provider call"
milestone: M5
priority: critical
status: planned
dependencies: [BARC-043, BARC-049, BARC-050]
optional_dependencies: []
complexity: medium
risk: high
---

# BARC-056: Metered provider gateway: budget reservation around every provider call

Milestone: [M5 — AI Provider Integration](../roadmap.md#m5)

## Problem statement

Fail-closed budget enforcement is only real if **every** provider call is preceded by a reservation and followed
by a commit. If adapters can be called directly, a single missed code path breaks the guarantee.

## Objective

Implement the metered provider gateway — the only path to a model client — that reserves worst-case cost,
calls the provider, commits reported usage and releases the remainder.

## Detailed implementation requirements

1. `IProviderGateway.CompleteAsync(GatewayRequest)` where the request contains the `ModelRequest`, selection
   result, run/task context and work class.
2. Before the call: estimate worst case = price(input tokens counted or conservatively bounded) + price(`MaxOutputTokens`)
   via [BARC-042](BARC-042.md); price unknown ⇒ `Refused(price-unknown)`; reserve across scopes from
   [BARC-044](BARC-044.md); denial ⇒ `Refused(budget)` with scope.
3. Input token bound: use a provider token-count capability if declared, otherwise a conservative upper bound
   (UTF-8 byte count) — never an optimistic estimate.
4. After the call: compute reported cost from `TokenUsage`; unknown output usage ⇒ commit the full reservation;
   commit, then release the remainder. Exceptions after the request was sent ⇒ commit full reservation.
5. Records a `CostRecord` per call and an audit event (provider, model, request id, reservation id, cost kinds).
6. Adapters are registered with the gateway; no other component holds an `IModelClient` (architecture test).
7. Wraps the resilience decorator ([BARC-053](BARC-053.md)) so each attempt reserves separately.

## Relevant components

- `src/Barc.Core/Providers/ProviderGateway.cs`; ledger ([BARC-043](BARC-043.md)); fake provider
  ([BARC-050](BARC-050.md)).

## Proposed approach

Implement and fully test against the scripted fake provider before any real adapter exists; real adapters
depend on this task.

## Expected artifacts

- Gateway, request/result types, architecture test, tests with fake ledger and fake provider.

## Acceptance criteria

- [ ] No price ⇒ no call (fake provider records zero requests).
- [ ] Budget denial ⇒ no call; result names the scope.
- [ ] Response without output usage ⇒ full reservation committed.
- [ ] Exception after send ⇒ full reservation committed; exception before send ⇒ reservation released.
- [ ] Architecture test fails if any type outside the gateway depends on `IModelClient`.
- [ ] If reported usage exceeds the reservation for a call, the excess is committed, a budget anomaly is recorded, and further calls to that model are refused for the rest of the run (see `docs/architecture/budget.md`).

## Required tests

- All paths above; concurrency of two tasks sharing a run budget; idempotency key propagation.

## Security considerations

This is the central cost-control choke point; keep it small and heavily tested. Biased toward overcounting.

## Documentation updates

- `docs/architecture/budget.md` and `docs/architecture/ai-providers.md` — gateway sequence diagram.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-043](BARC-043.md) — Budget ledger with reservations, fail-closed
  - [BARC-049](BARC-049.md) — Provider abstraction: capabilities, model descriptors and request/response contracts
  - [BARC-050](BARC-050.md) — Deterministic scripted fake provider
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
- A Mermaid sequence diagram (reserve → call → commit/release) in `docs/architecture/budget.md` matches the code paths.
