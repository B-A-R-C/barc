# AI provider architecture

> **Status:** Implemented in 0.1: the provider taxonomy enums (`ProviderKind`, `BillingModel`, `ModelTier`,
> `ReasoningEffort`, `AgentActivity` in `Barc.Core.Providers`) and validation of the `providers` and `models`
> configuration sections. · Planned: everything else on this page — abstraction, gateway, adapters
> ([BARC-049](../roadmap/tasks/BARC-049.md) … [BARC-059](../roadmap/tasks/BARC-059.md)). BARC 0.1 never calls
> a provider; enabling one produces a `CFG0200` warning.

Decision record: [ADR-0007](../decisions/0007-provider-integration-taxonomy.md). Budget interaction:
[budget.md](budget.md). Credential handling: [operations/authentication-and-secrets.md](../operations/authentication-and-secrets.md).

## Goals and non-goals

Goals:

- Interchangeable providers behind one contract, **without pretending they are identical**.
- Every provider call is metered, budget-checked, cancellable, logged and attributable to a task.
- Deterministic tests without network access (scripted fake provider, [BARC-050](../roadmap/tasks/BARC-050.md)).
- No model names, prices or capability values in business logic.

Non-goals:

- A general-purpose LLM SDK. BARC implements exactly what its activities (discovery, planning, implementation,
  review) need.
- Hiding vendor differences. Capabilities a model lacks are reported, not emulated silently.

## Integration styles

The four styles are modelled by `ProviderKind`. They are different *architectures*, not variants of one.

| Aspect | `direct-api` | `agent-sdk` | `coding-cli` | `hosted-agent` |
|---|---|---|---|---|
| Who runs the tool loop | BARC controller | Vendor SDK inside a BARC process | Vendor CLI subprocess | Vendor service |
| Where tools execute | BARC sandbox runner, after controller policy check | Tools registered by BARC (plus any SDK built-ins, which must be disabled or sandboxed) | Inside the CLI's environment — must be the sandbox | Vendor infrastructure |
| Where the credential must exist | Controller only | The process hosting the SDK | Where the CLI runs (sandbox) unless injected by an egress proxy | Vendor account; BARC holds an API/integration token |
| Per-call budget enforcement | Yes (reserve before each request) | Per turn, if the SDK exposes hooks | Usually only coarse (process limits, post-hoc usage) | Vendor-side only |
| Usage visibility | Provider-reported tokens per request | SDK-dependent | Varies; often aggregate | Vendor reporting |
| Cancellation | Abort the HTTP request | SDK-dependent | Kill process tree | Vendor API, if any |
| Determinism in tests | High (fake provider) | Medium | Low | Low |
| Status in BARC | **First target** (M5) | Evaluated later | Evaluated in [BARC-108](../roadmap/tasks/BARC-108.md) | Out of scope until reviewed |

Acceptance conditions for non-direct styles (from ADR-0007): they run inside the sandbox, credentials are
injected by an egress proxy rather than visible to the sandbox, and usage is observable enough to enforce budgets
fail-closed. A style that cannot meet these is not supported, regardless of capability.

```mermaid
flowchart LR
  subgraph Controller["barc controller (trusted)"]
    A[Activity: discovery / planning / implementation / review] --> S[Model selection resolver]
    S --> G[Metered provider gateway]
    G --> AD[Provider adapter]
    TL[BARC tool loop] --> G
  end
  AD -->|HTTPS, credential attached here only| P[(Provider API)]
  TL -->|policy-checked tool calls| R[sandbox runner]
  R -->|tool results: untrusted data| TL
```

## Capability model

Capabilities are **data** attached to a model descriptor, supplied by the adapter's static knowledge *and*
overridable by central policy (operators can disable a capability or correct a value). Callers declare what they
require; the resolver fails if no permitted model satisfies the requirement.

| Capability | Type | Used for |
|---|---|---|
| `structured_output` | none / json-mode / json-schema | Findings, plans, review verdicts ([BARC-058](../roadmap/tasks/BARC-058.md)) |
| `tool_calling` | bool + parallel-calls flag | Implementation tool loop ([BARC-074](../roadmap/tasks/BARC-074.md)) |
| `streaming` | bool | Progress reporting, early cancellation |
| `reasoning_effort_control` | none / discrete levels | Mapping `ReasoningEffort`; ignored-and-reported when absent |
| `context_window_tokens` | integer | Context budgeting for discovery passes |
| `max_output_tokens` | integer | Worst-case cost reservation (required — see budget) |
| `usage_reporting` | none / per-request / per-request-with-cache-detail | Budget commit; `none` ⇒ model unusable (fail closed) |
| `prompt_caching` | none / explicit / automatic | Cost estimation only; never assumed for correctness |
| `cancellation` | per-request / none | Timeouts and budget aborts |
| `session_recovery` | none / server-side conversation id | Resuming long implementation loops; BARC never depends on it for correctness and keeps its own transcript |

Rules:

- A capability not declared is treated as **absent**.
- Capability values come from adapter metadata reviewed in code review plus central-policy overrides — they are
  verified against current vendor documentation at implementation time, never inferred from model names.
- If a requested optional capability (e.g. reasoning effort) is absent, the call proceeds and the run report
  records the degradation. If a required capability is absent, resolution fails.

## Model descriptors and selection

Repository configuration expresses requirements per activity as a tier (`economy` / `standard` / `frontier`),
an optional provider id, an optional explicit model id and a reasoning effort. Central policy maps tiers to
concrete models and holds the allowlist.

```mermaid
flowchart TD
  R[Activity requirement<br/>repo config: tier, provider?, model?, effort] --> F{Explicit model?}
  F -- yes --> AL{In central allowlist?}
  F -- no --> TM[Central policy tier→model map<br/>for enabled providers]
  AL -- no --> X[Fail: model not permitted]
  AL -- yes --> C
  TM --> C{Capabilities satisfied?<br/>price known? budget scope open?}
  C -- no --> Y[Try next candidate in policy order, else fail]
  C -- yes --> M[Resolved model descriptor]
```

Resolution is deterministic: candidates are ordered by central policy, never by runtime latency or price
discovery. Implemented by [BARC-052](../roadmap/tasks/BARC-052.md).

## Contracts (planned)

The following sketch shows the intended shape of the ports in `Barc.Core.Providers`
([BARC-049](../roadmap/tasks/BARC-049.md)). **It is not implemented and will change during that task.**

```csharp
// PLANNED — illustrative only.
public sealed record ModelDescriptor(
    string ProviderId, string ModelId, ModelTier Tier, ModelCapabilities Capabilities);

public sealed record ModelRequest(
    TaskId? Task, AgentActivity Activity, ModelDescriptor Model,
    IReadOnlyList<PromptSegment> Prompt,        // each segment carries provenance: system | policy | untrusted(source)
    IReadOnlyList<ToolDefinition> Tools,
    OutputContract? Output,                      // JSON schema for structured output
    int MaxOutputTokens,                         // mandatory: bounds worst-case cost
    ReasoningEffort? Effort);

public sealed record ModelResponse(
    IReadOnlyList<ContentPart> Content,          // text | tool-call | structured
    StopReason StopReason,
    TokenUsage? ReportedUsage,                   // null => gateway treats cost as unknown (fail closed)
    string ProviderRequestId);

public interface IModelClient                     // implemented by adapters
{
    ValueTask<ModelResponse> SendAsync(ModelRequest request, CancellationToken cancellationToken);
}

public interface IModelGateway                    // the only entry point for activities
{
    ValueTask<ModelResponse> SendAsync(ModelRequest request, BudgetContext budget, CancellationToken cancellationToken);
}
```

Activities depend on `IModelGateway`, never on adapters. Adapters are only constructed by the composition root
and are wrapped by the gateway.

## Metered gateway

[BARC-056](../roadmap/tasks/BARC-056.md). Every call follows the same path:

1. Resolve the price for the model from the operator price table ([BARC-042](../roadmap/tasks/BARC-042.md));
   unknown price ⇒ refuse.
2. Estimate worst case: input tokens (counted or conservatively estimated) + `MaxOutputTokens`, priced.
3. Reserve against all applicable budget scopes; any failure ⇒ refuse without calling.
4. Call the adapter under the task's cancellation token and wall-clock limit.
5. Commit reported usage (`CostKind.Reported`); release the unused remainder. Missing usage ⇒ commit the full
   reservation and mark the model as degraded for the run.
6. Emit an activity, a metric sample and an audit event linking task, model, request id and cost.

Retries happen *inside* steps 3–5: each retry is a new reservation, so retries can never exceed the budget.

## Authentication

- Credentials are referenced by central policy (environment variable name or secret-store reference), never by
  repository configuration, and are loaded only in the controller ([BARC-051](../roadmap/tasks/BARC-051.md)).
- Adapters receive an opaque credential handle; logs and exceptions redact it.
- The sandbox runner never holds provider credentials. For future CLI/SDK styles, an egress proxy attaches the
  credential outside the sandbox ([BARC-108](../roadmap/tasks/BARC-108.md)).

## Rate limits, retries, timeouts, cancellation

[BARC-053](../roadmap/tasks/BARC-053.md) provides a shared resilience policy; adapters classify errors:

| Class | Examples | Behavior |
|---|---|---|
| `transient` | network reset, 5xx, overloaded | Retry with jittered exponential backoff, bounded attempts, each re-reserved |
| `rate-limited` | 429 with or without retry hint | Honor provider retry hint up to a cap; otherwise backoff; counts against run wall-clock |
| `request-invalid` | 4xx schema/parameter errors | No retry; task step fails with diagnostic |
| `auth` | 401/403 | No retry; run stops for that provider; operator alert |
| `content-refused` | provider policy refusal | No retry; recorded as a step outcome |
| `unknown` | anything unclassified | Treated as non-retryable failure |

Every request has a timeout derived from the remaining task wall-clock budget. Cancellation propagates from the
run (CI cancellation, budget exhaustion, operator abort) to the HTTP request.

## Billing eligibility

`BillingModel` (`api-usage`, `subscription`, `enterprise-contract`, `self-hosted`) is a **required** field per
provider; it is never derived from `ProviderKind`. Whether a particular product, credit or allowance covers a
particular kind of usage is a vendor-terms question. BARC therefore:

- records funding sources and their eligibility rules as operator-declared configuration ([budget.md](budget.md));
- never assumes that subscription allowances, promotional credits and API credits are interchangeable;
- never claims a remaining balance unless a documented, verified API reports it.

## Prompt construction and untrusted content

[BARC-057](../roadmap/tasks/BARC-057.md). Prompts are assembled from typed segments with provenance. Repository
content, issue text, PR comments and tool output are wrapped as delimited, labelled *data* segments. This reduces
but does not prevent prompt injection; the real controls are outside the model: tool calls are checked by the
controller, the sandbox holds no secrets, change sets are checked on the actual diff, and policy is not
modifiable by anything the model produces. See [security/threat-model.md](../security/threat-model.md).

## Explicit non-assumptions

BARC does **not** assume that:

- all providers support tool calling, structured output, streaming, caching or reasoning controls;
- token counts are comparable across providers or that a tokenizer is available locally;
- prices are stable, public, or identical across regions/accounts;
- a model id remains available or behaves the same over time;
- provider-reported usage arrives for failed or cancelled requests;
- server-side sessions survive; BARC keeps its own transcript in the step journal.

## Planned adapters and tasks

| Task | Deliverable |
|---|---|
| [BARC-049](../roadmap/tasks/BARC-049.md) | Contracts, capability model, descriptors |
| [BARC-050](../roadmap/tasks/BARC-050.md) | Scripted fake provider |
| [BARC-051](../roadmap/tasks/BARC-051.md) | Credential sources, redaction, isolation |
| [BARC-052](../roadmap/tasks/BARC-052.md) | Model selection resolver |
| [BARC-053](../roadmap/tasks/BARC-053.md) | Shared resilience policy and error classification |
| [BARC-054](../roadmap/tasks/BARC-054.md) | Anthropic Messages API adapter (`Barc.Providers.Anthropic`) |
| [BARC-055](../roadmap/tasks/BARC-055.md) | OpenAI Responses API adapter (`Barc.Providers.OpenAI`) |
| [BARC-056](../roadmap/tasks/BARC-056.md) | Metered gateway (blocks both real adapters) |
| [BARC-057](../roadmap/tasks/BARC-057.md) | Prompt assembly with provenance |
| [BARC-058](../roadmap/tasks/BARC-058.md) | Structured output enforcement |
| [BARC-059](../roadmap/tasks/BARC-059.md) | Opt-in live conformance suite |

Future providers (Gemini, OpenAI-compatible endpoints, local models, enterprise endpoints) implement
`IModelClient` with their own capability metadata; see [extensibility.md](extensibility.md).
