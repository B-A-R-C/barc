---
id: BARC-107
title: "Optional OTLP exporter integration"
milestone: M11
priority: low
status: planned
dependencies: [BARC-028]
optional_dependencies: []
complexity: small
risk: low
---

# BARC-107: Optional OTLP exporter integration

Milestone: [M11 — Production Hardening](../roadmap.md#m11)

## Problem statement

BARC emits traces and metrics through `ActivitySource("Barc")` and `Meter("Barc")` ([BARC-028](BARC-028.md)) with no
exporter. Enterprise operators want these in their observability stack via OpenTelemetry Protocol (OTLP).

## Objective

Provide an optional, off-by-default OTLP export that operators enable from central policy or environment, without
adding exporter dependencies to users who do not need them.

## Detailed implementation requirements

1. Exporter packages (OpenTelemetry SDK + OTLP exporter) are referenced only by an optional component (assembly or
   build flavor); document the trade-off and choose in a short ADR.
2. Configuration via standard `OTEL_EXPORTER_OTLP_*` environment variables in the controller environment; repository
   configuration cannot enable or redirect telemetry.
3. Export only controller telemetry; nothing from the sandbox runner is exported directly.
4. Apply the redaction rules from BARC-028; never export prompts, repository content or secrets as attributes.
5. Resource attributes: service name `barc`, version, run id; no user personal data.
6. Export failures never fail a run (logged at warning).

## Relevant components

- `Barc.Cli` composition root; optional `Barc.Telemetry.Otlp` component.

## Proposed approach

Keep the core free of OpenTelemetry SDK dependencies; wire the SDK listener only when enabled.

## Expected artifacts

- Optional telemetry component, ADR, docs, tests with an in-memory exporter.

## Acceptance criteria

- [ ] Without configuration, no exporter packages are loaded and no network connections are attempted.
- [ ] With configuration, spans and metrics for a run arrive at a test collector (in-memory exporter test).
- [ ] An attribute audit test proves no attribute contains prompt or file content.

## Required tests

- In-memory exporter capture test; redaction test; export-failure tolerance test.

## Security considerations

- Telemetry endpoints are operator-controlled; data minimization by default.

## Documentation updates

- `docs/architecture/observability.md`, `docs/operations/logging-and-diagnostics.md`.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-028](BARC-028.md) — Telemetry conventions: activities, metrics, log event ids and redaction
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
