---
id: BARC-054
title: "Anthropic Messages API adapter (direct API)"
milestone: M5
priority: high
status: planned
dependencies: [BARC-049, BARC-051, BARC-053, BARC-056]
optional_dependencies: [BARC-052]
complexity: large
risk: medium
---

# BARC-054: Anthropic Messages API adapter (direct API)

Milestone: [M5 — AI Provider Integration](../roadmap.md#m5)

## Problem statement

Anthropic Claude is an initial target provider. BARC needs a direct-API adapter (ADR-0007) implementing the
provider contracts from [BARC-049](BARC-049.md), callable only through the metered gateway.

## Objective

Implement `Barc.Providers.Anthropic`: a Messages API client supporting text, tool calling, structured output where
available, usage reporting and cancellation, mapping all vendor specifics into BARC contracts.

## Detailed implementation requirements

1. New assembly `src/Barc.Providers.Anthropic` referencing `Barc.Core` only (plus BCL `HttpClient`); evaluate the
   official SDK against ADR-0004 — prefer direct HTTP if the SDK adds significant transitive dependencies.
2. Endpoint, API version header and request/response shapes: **verify against current vendor documentation at
   implementation time**; keep them in one mapping class with links in comments.
3. Map `ModelRequest` → vendor request: system instructions, messages, tool definitions, `MaxOutputTokens`,
   reasoning/effort controls only if the descriptor declares support.
4. Map responses: content blocks, tool use, stop reasons (unknown → `Other(raw)`), usage fields → `TokenUsage`
   (unreported fields stay `null`).
5. Map HTTP/vendor errors to `ProviderErrorKind` including retry-after headers.
6. Credential via [BARC-051](BARC-051.md) handler; base URL configurable in central policy for enterprise
   gateways; TLS required.
7. Construction of the client is internal; only the gateway factory ([BARC-056](BARC-056.md)) can obtain one.
8. No model ids or prices in code.

## Relevant components

- `src/Barc.Providers.Anthropic/` (new), `src/Barc.Cli` composition.

## Proposed approach

Recorded-response tests: store sanitized example payloads (written from vendor docs, not captured secrets) as
fixtures and test mapping both ways; live tests belong to [BARC-059](BARC-059.md).

## Expected artifacts

- Adapter assembly, mapping classes, fixture-based tests, contract test subclass.

## Acceptance criteria

- [ ] Passes `ModelClientContractTests` using an `HttpMessageHandler` fake with fixture payloads.
- [ ] Usage fields absent in a fixture map to `null`, not `0`.
- [ ] 429 with retry-after maps to `RateLimited` with the delay.
- [ ] The adapter cannot be constructed outside the gateway (internal constructor; architecture test).
- [ ] No vendor model id string literals in `src/`.

## Required tests

- Request mapping (tools, schema, effort), response mapping (text, tool use, stop reasons), error mapping,
  cancellation propagates to `HttpClient`.

## Security considerations

Responses are untrusted; tool-call arguments are passed on as data for validation ([BARC-058](BARC-058.md)).
Request/response bodies are not logged by default.

## Documentation updates

- `docs/architecture/ai-providers.md` — Anthropic adapter notes.
- `docs/operations/authentication-and-secrets.md` — configuring the Anthropic credential.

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
