---
id: BARC-100
title: "Signed webhook review adapter"
milestone: M10
priority: medium
status: planned
dependencies: [BARC-098]
optional_dependencies: []
complexity: medium
risk: medium
---

# BARC-100: Signed webhook review adapter

Milestone: [M10 — Review Integrations](../roadmap.md#m10)

## Problem statement

Enterprises often have their own approval systems. BARC needs a generic, secure way to send review requests and
receive decisions without a bespoke adapter for each system.

## Objective

Implement a webhook review adapter: BARC sends signed review requests to an operator-configured endpoint and
accepts signed decisions back, mapped to `ReviewDecision`s.

## Detailed implementation requirements

1. Endpoint URL, signing key reference and allowed reviewer identity mapping come from central policy, never from
   repository configuration.
2. Outbound requests: JSON body following `schemas/barc-review-request.v1.schema.json`; headers include a timestamp,
   a unique delivery id and an HMAC-SHA256 signature over `timestamp + "." + body`.
3. Inbound decisions: either polled (`GET` with delivery id) or delivered as a signed document that BARC ingests via
   `barc review ingest --file`; signature, timestamp freshness (default ±5 min) and delivery-id uniqueness are verified.
4. Decision documents must reference the change-set hash; unknown or stale hashes are rejected.
5. Reviewer kind is asserted by the external system and mapped through the operator's identity mapping; unmapped
   identities are treated as `system` (advisory).
6. Timeouts, retries with backoff and a maximum payload size (1 MiB) apply.
7. Secrets: signing keys loaded via the credential handling of [BARC-051](BARC-051.md); never logged.

## Relevant components

- `Barc.Core.Review` port; new `Barc.Integrations.Webhook` code (assembly only if a dependency requires it; prefer
  BCL `HttpClient` and `System.Security.Cryptography`).

## Proposed approach

Spec-first: publish the request and decision JSON Schemas, then implement against them; the HAIRS contract
([BARC-101](BARC-101.md)) may reuse this envelope.

## Expected artifacts

- `schemas/barc-review-request.v1.schema.json`, `schemas/barc-review-decision.v1.schema.json`, adapter code, tests.

## Acceptance criteria

- [ ] Requests carry a verifiable signature; a test verifier validates them.
- [ ] Decisions with invalid signatures, stale timestamps, replayed delivery ids or unknown change-set hashes are rejected.
- [ ] Unmapped reviewer identities never count as human approval.
- [ ] Payloads over the limit are rejected without being parsed.

## Required tests

- Signature round-trip and tamper tests; replay test; clock-skew boundary tests.
- Schema conformance of emitted requests.

## Security considerations

- Use constant-time signature comparison.
- Endpoint must be HTTPS; URL is operator-controlled; no redirects followed to other hosts.

## Documentation updates

- `docs/integrations/review-systems.md` (webhook contract).
- `docs/operations/authentication-and-secrets.md` (signing key handling).

## Dependencies

- **Blocking** (must be done first):
  - [BARC-098](BARC-098.md) — Review gateway port, decision model and independence rules
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
