---
id: BARC-053
title: "Shared provider resilience: retries, rate limits, timeouts, cancellation"
milestone: M5
priority: high
status: planned
dependencies: [BARC-049]
optional_dependencies: []
complexity: medium
risk: medium
---

# BARC-053: Shared provider resilience: retries, rate limits, timeouts, cancellation

Milestone: [M5 — AI Provider Integration](../roadmap.md#m5)

## Problem statement

Provider calls fail transiently (rate limits, overload, network errors). Naive retries multiply cost, can
duplicate side effects and can hide persistent errors. Each adapter must not reinvent this.

## Objective

Provide one resilience pipeline for provider calls: classification-based retry with bounded attempts, honoring
retry-after, jittered backoff, per-attempt and overall timeouts, and cancellation.

## Detailed implementation requirements

1. Retry only `RateLimited`, `Overloaded`, `Transient` errors; never `Authentication`, `InvalidRequest`,
   `ContentRefused`, `ContextTooLarge`, or `Unknown`.
2. Max attempts and overall deadline from central policy (defaults: 3 attempts, 2 minutes); bounded by the task
   scope from [BARC-046](BARC-046.md).
3. Honor `retry-after` when provided, capped by the remaining deadline; otherwise exponential backoff with full
   jitter (deterministic in tests via injectable random source).
4. **Every retry is a new budget reservation** through the gateway; a failed attempt's reservation is committed
   with whatever usage was reported or kept as spent if unknown (no free retries).
5. Idempotency key reused across attempts for providers that support it (capability), else noted in the audit.
6. A circuit breaker per (provider, model): after N consecutive failures, open for a cooldown; open circuits
   return `ProviderUnavailable` immediately.
7. Telemetry: attempt count, delay, classification per attempt.

## Relevant components

- `src/Barc.Core/Providers/Resilience/` (implemented with BCL only; evaluate whether `Microsoft.Extensions.Http.Resilience`
  is justified — if not, keep it hand-written and small).

## Proposed approach

A decorator around `IModelClient` used by the gateway. Keep the policy data-driven and testable with a fake clock.

## Expected artifacts

- `ResilientModelClient.cs`, `RetryPolicy.cs`, `CircuitBreaker.cs`, tests.

## Acceptance criteria

- [ ] Non-retryable errors are attempted exactly once.
- [ ] Retry-after of 10 s with 5 s remaining deadline results in no retry and a timeout outcome.
- [ ] Each attempt triggers a separate reservation (verified with fake ledger).
- [ ] Circuit opens after the configured failures and closes after cooldown (fake clock).

## Required tests

- Classification matrix, backoff bounds, cancellation during delay, circuit breaker transitions.

## Security considerations

Unbounded retries are a cost amplification vector; attempt and deadline caps plus per-attempt reservations
bound it.

## Documentation updates

- `docs/architecture/ai-providers.md` — retry and rate-limit behavior.
- `docs/architecture/persistence-and-recovery.md` — error handling cross-reference.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-049](BARC-049.md) — Provider abstraction: capabilities, model descriptors and request/response contracts
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.

