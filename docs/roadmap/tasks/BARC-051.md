---
id: BARC-051
title: "Provider credential handling: secret sources, redaction and isolation"
milestone: M5
priority: critical
status: planned
dependencies: [BARC-049, BARC-028]
optional_dependencies: []
complexity: medium
risk: high
---

# BARC-051: Provider credential handling: secret sources, redaction and isolation

Milestone: [M5 — AI Provider Integration](../roadmap.md#m5)

## Problem statement

Provider API keys are the most valuable secrets BARC holds. They must be obtained from trusted sources only, never
appear in logs, reports, prompts or the sandbox, and never be readable by repository-controlled processes.

## Objective

Implement credential acquisition, in-memory handling and redaction for provider credentials, and verify that no
credential crosses the controller/sandbox boundary.

## Detailed implementation requirements

1. `ICredentialSource` implementations: environment variable (name configured in central policy, never in repo
   config) and file (path from central policy, permission check on Unix: not group/world readable). Extensible
   for secret managers later.
2. `ProviderCredential` wraps the secret; `ToString()` returns `***`; it is not serializable (throws on
   System.Text.Json serialization); exposes the value only through a scoped accessor used by adapters' HTTP
   handlers.
3. After reading from an environment variable, the controller removes it from its process environment so child
   processes cannot inherit it; child processes are additionally started with an explicit, minimal environment
   ([BARC-070](BARC-070.md)).
4. A `RedactionRegistry` registers every loaded secret; log formatting and report rendering scrub registered
   values and known secret patterns (reuse `SecretPatterns`) before output.
5. Credentials are loaded lazily, only for providers that are enabled in the effective policy.
6. Missing credential for an enabled provider ⇒ provider unavailable (fail closed), clear diagnostic without the
   variable's value.

## Relevant components

- `src/Barc.Core/Security/` (`ProviderCredential`, `RedactionRegistry`), `src/Barc.Cli` composition,
  telemetry conventions from [BARC-028](BARC-028.md).

## Proposed approach

Treat redaction as defense in depth; the primary control is never passing secrets to places that output them.

## Expected artifacts

- Credential types, sources, redaction registry, logger output scrubbing, tests.

## Acceptance criteria

- [ ] A test logs, reports and serializes objects containing a credential; output never contains the value.
- [ ] After loading, the environment variable is no longer visible to a spawned child process (integration test).
- [ ] A world-readable credential file is rejected on Linux/macOS.
- [ ] Repository configuration has no way to name a credential source (schema test).

## Required tests

- Redaction of exact value, value embedded in longer strings, and value split across log arguments.
- Child-process environment inheritance test.

## Security considerations

Core secret-exfiltration control. Note limitations honestly: memory of the controller process is not protected
against a compromised controller; the trust model assumes the controller host is trusted.

## Documentation updates

- `docs/operations/authentication-and-secrets.md` — provider credentials.
- `docs/security/threat-model.md` — secret exfiltration controls.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-049](BARC-049.md) — Provider abstraction: capabilities, model descriptors and request/response contracts
  - [BARC-028](BARC-028.md) — Telemetry conventions: activities, metrics, log event ids and redaction
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.

