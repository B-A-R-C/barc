---
id: BARC-055
title: "OpenAI Responses API adapter (direct API)"
milestone: M5
priority: high
status: planned
dependencies: [BARC-049, BARC-051, BARC-053, BARC-056]
optional_dependencies: [BARC-052]
complexity: large
risk: medium
---

# BARC-055: OpenAI Responses API adapter (direct API)

Milestone: [M5 — AI Provider Integration](../roadmap.md#m5)

## Problem statement

OpenAI is the second initial target provider, including Codex-compatible workflows. The direct API adapter is
needed first; coding CLIs are evaluated separately ([BARC-108](BARC-108.md)).

## Objective

Implement `Barc.Providers.OpenAI`: a Responses API client implementing the provider contracts, callable only
through the metered gateway.

## Detailed implementation requirements

1. New assembly `src/Barc.Providers.OpenAI` referencing `Barc.Core`; prefer direct HTTP unless the official SDK
   is justified under ADR-0004.
2. Endpoint, request/response shapes, structured-output and reasoning-effort controls: **verify against current
   vendor documentation at implementation time**; isolate in one mapping class.
3. Map tools, output schema (only if declared), `MaxOutputTokens`, effort; map output items, function calls,
   stop/incomplete reasons, usage (including reasoning tokens if reported).
4. Error and retry-after mapping to `ProviderErrorKind`.
5. Base URL configurable in central policy to support OpenAI-compatible endpoints; compatibility with such
   endpoints is not assumed — capabilities come from their descriptors.
6. Same gateway-only construction rule as [BARC-054](BARC-054.md).

## Relevant components

- `src/Barc.Providers.OpenAI/` (new).

## Proposed approach

Mirror the Anthropic adapter's structure so both are reviewed against the same contract tests.

## Expected artifacts

- Adapter assembly, mapping, fixtures, contract tests.

## Acceptance criteria

- [ ] Passes `ModelClientContractTests` with fixture payloads.
- [ ] Reasoning tokens reported separately map to `ReasoningTokens`; absent → `null`.
- [ ] Function-call arguments are delivered as raw JSON for validation, not deserialized into business types.
- [ ] Gateway-only construction enforced.

## Required tests

- Request/response/error mapping; incomplete responses (output limit reached) map to a distinct stop reason.

## Security considerations

As for [BARC-054](BARC-054.md). Custom base URLs must use HTTPS unless central policy explicitly allows a
loopback endpoint for local models.

## Documentation updates

- `docs/architecture/ai-providers.md` — OpenAI adapter notes.
- `docs/operations/authentication-and-secrets.md` — OpenAI credential.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-049](BARC-049.md) — Provider abstraction: capabilities, model descriptors and request/response contracts
  - [BARC-051](BARC-051.md) — Provider credential handling: secret sources, redaction and isolation
  - [BARC-053](BARC-053.md) — Shared provider resilience: retries, rate limits, timeouts, cancellation
  - [BARC-056](BARC-056.md) — Metered provider gateway: budget reservation around every provider call
- **Optional** (useful, not required):
  - [BARC-052](BARC-052.md) — Model selection resolver

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
- Mapping code cites the vendor documentation pages used, with the date they were checked.
