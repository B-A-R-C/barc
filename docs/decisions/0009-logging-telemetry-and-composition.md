# ADR-0009: Logging, telemetry and composition without a DI container at bootstrap

- Status: Accepted
- Date: 2026-11-30

## Context

BARC needs structured, redactable logs from day one and traces/metrics once it calls providers and runs
workflows. Many .NET applications adopt the generic host and a DI container by default; at bootstrap BARC has
one implementation of everything and two commands.

## Decision

1. **Logging:** `Microsoft.Extensions.Logging` with the console provider writing to standard error, using
   source-generated `[LoggerMessage]` methods (analyzer-enforced).
2. **Tracing and metrics:** use the BCL's `System.Diagnostics.ActivitySource` and `System.Diagnostics.Metrics.Meter`,
   which are OpenTelemetry-compatible without any package dependency. Exporters (OTLP) are an optional add-on
   (BARC-107). Conventions are defined in BARC-028.
3. **Redaction:** secrets are never logged; values from untrusted sources are logged as data with bounded length.
4. **Composition:** no DI container and no generic host at bootstrap. `Barc.Cli` composes objects explicitly.
   `Microsoft.Extensions.DependencyInjection` is introduced by BARC-030 when the first port has more than one
   production implementation.

## Consequences

- Minimal dependency surface now; a clear trigger for introducing DI later.
- Telemetry can be enabled in enterprise environments without forcing exporter dependencies on everyone.

## Alternatives considered

- **Serilog / NLog:** capable, but unnecessary given M.E.Logging and an OTel path.
- **Generic host from the start:** brings configuration, hosting and DI packages the CLI does not need yet.
