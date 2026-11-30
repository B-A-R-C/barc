# ADR-0007: Provider integration taxonomy; direct APIs with a BARC-owned tool loop first

- Status: Accepted
- Date: 2026-11-30

## Context

"Using an AI provider" covers four very different integration styles. They differ in who runs the agent loop,
where tools execute, where credentials must be present, what usage data is observable, and how usage is billed.
Treating them as interchangeable would either leak credentials into untrusted environments or make budget and
audit guarantees impossible.

| Style | Example | Tool loop owned by | Where tools run | Credential location | Usage visibility | Cancellation |
|---|---|---|---|---|---|---|
| **Direct model API** | Anthropic Messages API, OpenAI Responses API | BARC | BARC sandbox runner | Controller only | Per request (provider-reported tokens) | Per request |
| **Agent SDK** | Vendor agent SDKs | SDK inside BARC's process | Tools BARC registers (or SDK built-ins) | Process running the SDK | Per turn, SDK-dependent | SDK-dependent |
| **Coding CLI** | Vendor coding CLIs run as subprocesses | The CLI | Wherever the CLI runs (must be the sandbox) | Must be present where the CLI runs | Often aggregate only; varies | Process kill |
| **Hosted coding agent** | Vendor-hosted agents working on a cloud copy | Vendor | Vendor infrastructure | Vendor account | Vendor reporting | Vendor API, if any |

Billing also differs: API usage, subscriptions/seats, enterprise agreements and promotional credits have
separate terms and are not interchangeable. Whether a given product's usage is covered by a given allowance is a
vendor policy question that BARC cannot infer.

## Decision

1. Model the integration style explicitly (`ProviderKind`) and the billing model explicitly (`BillingModel`);
   neither is ever defaulted from the other.
2. Express provider and model **capabilities** as data (structured output, tool calling, streaming, reasoning
   effort control, context window, usage reporting, prompt caching, cancellation). Callers request
   capabilities; the resolver (BARC-052) fails if no allowed model provides them. No business logic branches on
   model names.
3. The MVP implements **direct APIs only** (Anthropic and OpenAI), with a **BARC-owned tool loop** (BARC-074):
   the model proposes tool calls, the controller checks them against policy and forwards permitted ones to the
   sandbox runner. Credentials never enter the sandbox. Every request passes through the metered gateway
   (BARC-056) so budgets are enforced per call.
4. Coding CLIs and agent SDKs are evaluated later (BARC-108) and are acceptable only if (a) they run inside the
   sandbox, (b) the credential is injected by an egress proxy rather than exposed to the sandbox, and (c) usage
   is observable enough to enforce budgets fail-closed.
5. Hosted coding agents are out of scope until a review shows BARC can enforce path policy, validation and audit
   on their output; their output would be treated like any other untrusted change set.
6. Model names, prices and capability values are **configuration data** supplied by the operator (central
   policy, price table), never constants in code.

## Consequences

- BARC must build and maintain its own minimal coding tool loop. This costs effort and may initially be less
  capable than vendor agents, but gives full control over tool execution, auditing, budget checks and
  provider independence, and enables deterministic tests with a scripted fake provider (BARC-050).
- Adding a provider means implementing one adapter against stable contracts.

## Alternatives considered

- **Start with a vendor coding CLI:** fastest path to impressive demos, but places credentials and an
  autonomous tool loop next to untrusted code and limits budget enforcement to what the CLI reports.
- **A third-party multi-provider SDK:** adds a large dependency whose abstractions assume capability parity.
