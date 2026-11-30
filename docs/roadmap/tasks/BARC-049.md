---
id: BARC-049
title: "Provider abstraction: capabilities, model descriptors and request/response contracts"
milestone: M5
priority: critical
status: planned
dependencies: [BARC-041]
optional_dependencies: []
complexity: large
risk: medium
---

# BARC-049: Provider abstraction: capabilities, model descriptors and request/response contracts

Milestone: [M5 — AI Provider Integration](../roadmap.md#m5)

## Problem statement

BARC must support interchangeable providers without assuming capability parity (ADR-0007). The domain has
`ProviderKind`, `BillingModel`, `ModelTier`, `ReasoningEffort` and `AgentActivity`, but no contract for describing
what a provider or model can do or for exchanging requests and responses.

## Objective

Define the provider port: capability descriptors as data and provider-neutral request/response contracts that
direct-API adapters implement, so callers request capabilities instead of branching on vendor or model names.

## Detailed implementation requirements

1. `ModelDescriptor`: provider id, model id (opaque), tier, `ModelCapabilities`, context window (tokens),
   maximum output tokens, supported reasoning-effort mapping, source of the descriptor (central policy).
   Descriptors are **configuration data** supplied by the operator; adapters may validate but never invent them.
2. `ModelCapabilities` flags: `ToolCalling`, `StructuredOutput` (schema-constrained), `Streaming`,
   `ReasoningEffortControl`, `UsageReporting`, `PromptCaching`, `RequestCancellation`, `Vision`. Each capability
   must be declared explicitly; absent means unsupported.
3. `ModelRequest`: system instructions, ordered messages with content parts (`Text`, `UntrustedContent` with
   provenance — see [BARC-057](BARC-057.md), `ToolResult`), tool definitions (name, description, JSON schema),
   optional output schema, `MaxOutputTokens` (**required** — unbounded requests are not representable),
   reasoning effort, idempotency key, metadata for tracing.
4. `ModelResponse`: content parts, tool calls (name, arguments JSON, call id), stop reason (normalized enum
   with `Other(raw)`), `TokenUsage` (from [BARC-041](BARC-041.md); unknown components `null`), provider request id.
5. `IModelClient.CompleteAsync(ModelRequest, CancellationToken)`; optional `IStreamingModelClient`. A client
   rejects requests that need capabilities its descriptor does not declare (`CapabilityNotSupportedException`).
6. Errors normalized into `ProviderErrorKind` (`RateLimited`, `Overloaded`, `Authentication`, `InvalidRequest`,
   `ContentRefused`, `ContextTooLarge`, `Transient`, `Unknown`) carrying retry-after when provided.
7. `IProviderAdapter` exposes `ProviderKind`, health/self-check without spending (where supported), and creates
   clients. Only `DirectApi` is implemented in M5; other kinds are reserved.
8. No vendor SDK types in `Barc.Core`; vendor specifics live in adapter assemblies.

## Relevant components

- `src/Barc.Core/Providers/` (existing taxonomy enums) — new contracts.
- Planned adapters: `Barc.Providers.Anthropic` ([BARC-054](BARC-054.md)), `Barc.Providers.OpenAI` ([BARC-055](BARC-055.md)).

## Proposed approach

Model the intersection BARC actually needs (single-turn completion with tools and structured output), not the
union of vendor features. Vendor-specific request options go into an adapter-scoped, validated
`ProviderOptions` bag that business logic never reads. Verify each capability flag's meaning against current
vendor documentation when implementing adapters.

## Expected artifacts

- `ModelDescriptor.cs`, `ModelCapabilities.cs`, `ModelRequest.cs`, `ModelResponse.cs`, `ContentPart.cs`,
  `ToolDefinition.cs`, `ToolCall.cs`, `IModelClient.cs`, `IProviderAdapter.cs`, `ProviderError.cs`.
- Contract tests usable by every adapter (`ModelClientContractTests` base class).

## Acceptance criteria

- [ ] `ModelRequest` cannot be constructed without `MaxOutputTokens`.
- [ ] A request with an output schema sent to a descriptor without `StructuredOutput` fails before any I/O.
- [ ] No string literal in `src/` names a vendor model.
- [ ] `Barc.Core` still has no package references.
- [ ] Untrusted content parts preserve provenance through the contract (tested).

## Required tests

- Construction invariants; capability check failures; error kind mapping helpers; JSON schema validity of tool
  definitions (well-formed JSON).

## Security considerations

Requiring `MaxOutputTokens` makes worst-case cost computable (ADR-0011). Separating untrusted content in the
type system is the foundation of prompt-injection defenses. Provider request ids are logged; payloads are not
logged by default.

## Documentation updates

- `docs/architecture/ai-providers.md` — contracts and capability model.
- `docs/development/extension-development.md` — writing a provider adapter.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-041](BARC-041.md) — Usage and cost model: token usage and cost records by kind
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
- The contract test base class runs against the fake provider from [BARC-050](BARC-050.md) once it exists (tracked there).
