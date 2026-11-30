---
id: BARC-108
title: "Coding CLI adapter evaluation inside the sandbox with a credential-injecting proxy"
milestone: M11
priority: medium
status: planned
dependencies: [BARC-051, BARC-071]
optional_dependencies: []
complexity: large
risk: high
---

# BARC-108: Coding CLI adapter evaluation inside the sandbox with a credential-injecting proxy

Milestone: [M11 — Production Hardening](../roadmap.md#m11)

## Problem statement

Vendor coding CLIs and agent SDKs can be more capable than BARC's own tool loop, but they run their own tool loop and
normally need the provider credential in the process environment. ADR-0007 allows them only inside the sandbox, with
credentials injected by an egress proxy and with usage observable enough for fail-closed budgets.

## Objective

Evaluate whether at least one coding CLI can be operated under these constraints, and if so, implement a
`coding-cli` provider adapter behind a feature flag; otherwise document precisely why not.

## Detailed implementation requirements

1. Evaluation criteria (recorded per candidate, verified against current vendor documentation and terms of use):
   - can run non-interactively inside the rootless sandbox ([BARC-071](BARC-071.md));
   - accepts a proxy/base-URL configuration so the credential is injected by a controller-side egress proxy and never
     present in the sandbox;
   - permits restricting its built-in tools (file write scope, shell commands, network);
   - exposes per-request or per-session usage sufficient for budget reservation and reconciliation;
   - is cancellable by process termination without leaving remote state that keeps billing;
   - license and terms permit this automated use and the configured billing model.
2. Credential-injecting egress proxy: runs in the controller trust zone, allowlists only the provider API host,
   adds the authorization header, enforces per-request budget reservation (reserve on request, commit on response
   usage), and logs request metadata (not content).
3. The sandbox environment contains a dummy credential value only; tests assert the real credential never appears in
   the sandbox filesystem, environment or process arguments.
4. Change sets produced by the CLI are treated exactly like BARC tool-loop output: diff policy, validation, secret scan.
5. If a candidate fails a criterion, document it and do not implement an adapter for it.

## Relevant components

- `Barc.Runner` sandbox, credential handling ([BARC-051](BARC-051.md)), metered gateway concepts (BARC-056),
  new `Barc.Providers.CodingCli` (only if evaluation passes).

## Proposed approach

Time-box the evaluation; write findings into `docs/architecture/ai-providers.md` and an ADR (accepting or rejecting
coding CLI adapters) before writing adapter code.

## Expected artifacts

- Evaluation report section and ADR; egress proxy prototype; adapter behind a flag only if criteria pass.

## Acceptance criteria

- [ ] Evaluation table completed for ≥ 2 candidates with sources and verification dates.
- [ ] ADR records the decision.
- [ ] If implemented: canary-credential test proves no real credential in the sandbox; budget limits hold
      (reservation refused → request blocked by proxy).
- [ ] If implemented: adversarial corpus ([BARC-103](BARC-103.md)) passes with the CLI adapter.

## Required tests

- Proxy tests: host allowlist, header injection, budget refusal, metadata-only logging.
- Sandbox credential canary test.

## Security considerations

- A coding CLI is an autonomous tool loop next to untrusted code: all controls must hold without relying on the CLI's
  own permission prompts or safety features.

## Documentation updates

- `docs/architecture/ai-providers.md`, `docs/security/threat-model.md`, new ADR in `docs/decisions/`.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-051](BARC-051.md) — Provider credential handling: secret sources, redaction and isolation
  - [BARC-071](BARC-071.md) — Container sandbox backend: rootless, no network by default, resource limits
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
- No adapter ships enabled by default; the flag defaults to off.
