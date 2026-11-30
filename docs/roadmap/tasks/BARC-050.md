---
id: BARC-050
title: "Deterministic scripted fake provider"
milestone: M5
priority: critical
status: planned
dependencies: [BARC-049]
optional_dependencies: []
complexity: small
risk: low
---

# BARC-050: Deterministic scripted fake provider

Milestone: [M5 — AI Provider Integration](../roadmap.md#m5)

## Problem statement

Discovery, planning and the tool loop must be testable deterministically and without network access or spend.
Mocking frameworks are not used (ADR-0016); a scripted provider is needed.

## Objective

Implement a deterministic fake provider that replays scripted responses, records requests, reports realistic
usage and can simulate errors, and that passes the provider contract tests.

## Detailed implementation requirements

1. `ScriptedModelClient` takes an ordered script of steps: `Respond(ModelResponse)`, `Fail(ProviderErrorKind, retryAfter?)`,
   `Delay(TimeSpan)` (via `TimeProvider`), and optional request matchers (e.g. expected tool names).
2. Unexpected requests (script exhausted or matcher mismatch) throw with a diff-like message — tests fail loudly.
3. Usage reporting: configurable per step; default computes token counts with a documented deterministic
   approximation (e.g. UTF-8 bytes / 4) clearly labelled as fake.
4. A descriptor (`fake/scripted`) with configurable capabilities, so capability checks are testable.
5. Script files (`*.script.json`) loadable for golden end-to-end tests; schema documented.
6. Available to the CLI only behind a hidden, test-only switch or not at all; it must never be selectable through
   repository configuration.

## Relevant components

- `src/Barc.Core/Providers/Testing/` or a `tests/Barc.Testing/` shared project (decide by whether CLI dry runs
  need it; prefer test-only).

## Proposed approach

Keep it simple and strict; recorded requests are exposed for assertions (e.g. "untrusted content was delimited").

## Expected artifacts

- `ScriptedModelClient.cs`, `ScriptStep.cs`, script loader, contract test subclass.

## Acceptance criteria

- [ ] Passes the `ModelClientContractTests` from [BARC-049](BARC-049.md).
- [ ] Script exhaustion and matcher mismatch raise descriptive failures.
- [ ] Simulated `RateLimited` with retry-after is observable by resilience code.
- [ ] Not reachable from repository configuration (validator rejects provider id `fake`).

## Required tests

- Replay order, recording, error simulation, delay with fake clock, script file loading.

## Security considerations

A fake provider selectable in production could hide real behavior or bypass budgets; it is test-only.

## Documentation updates

- `docs/development/getting-started.md` — testing with the scripted provider.
- `docs/development/extension-development.md` — using it to test analyzers and adapters.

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

