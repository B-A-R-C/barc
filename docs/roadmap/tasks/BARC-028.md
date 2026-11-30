---
id: BARC-028
title: "Telemetry conventions: activities, metrics, log event ids and redaction"
milestone: M2
priority: medium
status: planned
dependencies: [BARC-005]
optional_dependencies: []
complexity: medium
risk: low
---

# BARC-028: Telemetry conventions: activities, metrics, log event ids and redaction

Milestone: [M2 — Domain Core, Persistence and Audit](../roadmap.md#m2)

## Problem statement

ADR-0009 commits to `ActivitySource`/`Meter`-based telemetry and source-generated logging, but no conventions
exist: names, attributes, event ids and redaction rules. Without them, telemetry becomes inconsistent and risks
leaking secrets or untrusted content.

## Objective

Define and implement telemetry conventions and redaction utilities used by all components.

## Detailed implementation requirements

1. `BarcTelemetry` static class in Core: `ActivitySource("Barc", version)`, `Meter("Barc", version)`.
2. Naming: activities `barc.<component>.<operation>` (e.g. `barc.config.load`, `barc.provider.request`);
   attributes `barc.*` plus OpenTelemetry semantic conventions where they exist (verify current GenAI semantic
   conventions at implementation time; do not invent attribute names that conflict).
3. Initial metrics (instruments created, recorded later by owning tasks): `barc.runs` (counter),
   `barc.findings` (counter, by category/outcome), `barc.provider.tokens` (counter, by direction/provider),
   `barc.cost` (counter, by cost kind and currency), `barc.task.duration` (histogram, seconds),
   `barc.validation.results` (counter, by outcome).
4. Log event ids: reserved ranges per component (Config 1000–1999, Cli 2000–2999, …) documented in a table;
   every `[LoggerMessage]` declares an explicit id.
5. Redaction: `Redact.Secret(string)` → `***`; `Redact.Untrusted(string, max)` → length-bounded, control
   characters escaped; analyzer-friendly guideline: never log raw provider request/response bodies.
6. Instrument `config validate` as the first consumer (activity + log ids).

## Relevant components

- `Barc.Core.Diagnostics` (new), `Barc.Cli`, `Barc.Configuration`.

## Proposed approach

Keep it dependency-free (BCL only). Add a test listener (`ActivityListener`, `MeterListener`) helper for tests.

## Expected artifacts

- `src/Barc.Core/Diagnostics/*.cs`, conventions doc, tests.

## Acceptance criteria

- [ ] `barc config validate` emits a `barc.config.load` activity with outcome attribute (verified by listener test).
- [ ] All existing `[LoggerMessage]` declarations have explicit event ids in their component range.
- [ ] `Redact.Untrusted` escapes control characters and enforces max length (tests).
- [ ] No package references added to `Barc.Core`.

## Required tests

- Activity/metric listener tests; redaction tests; a reflection test asserting event ids fall into ranges.

## Security considerations

Telemetry may be exported to third parties ([BARC-107](BARC-107.md)); treat attributes as externally visible.
Untrusted content in attributes enables log injection; always pass through `Redact.Untrusted`.

## Documentation updates

- `docs/architecture/observability.md` (conventions), `docs/operations/logging-and-diagnostics.md` (event id table).

## Dependencies

- **Blocking** (must be done first):
  - [BARC-005](BARC-005.md) — CLI skeleton: help, version and config validate
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
