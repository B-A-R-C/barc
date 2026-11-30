# ADR-0016: xUnit v3 on Microsoft.Testing.Platform

- Status: Accepted
- Date: 2026-11-30

## Context

The .NET 11 SDK's `dotnet test` requires Microsoft.Testing.Platform (MTP) for xUnit v3 projects; the legacy
VSTest integration is no longer supported in this configuration.

## Decision

Use **xUnit v3** with MTP (`global.json` → `"test": { "runner": "Microsoft.Testing.Platform" }`). Test projects
are executables; `dotnet test --solution Barc.slnx` runs all of them. No mocking library is added: ports are small
and hand-written fakes (including the scripted provider, BARC-050) keep tests deterministic and readable.

## Consequences

- Fewer test packages (no `Microsoft.NET.Test.Sdk`, no VSTest adapter).
- Contributors need an IDE or CLI that supports MTP (current Visual Studio, Rider and VS Code C# Dev Kit do).

## Alternatives considered

- **NUnit / MSTest:** equally capable; xUnit v3 chosen for its isolation defaults and ecosystem familiarity.
