# Coding conventions

> **Status:** Enforced today by [`.editorconfig`](../../.editorconfig), [`Directory.Build.props`](../../Directory.Build.props)
> and CI. Rules marked *(review)* are checked by reviewers, not tools.

## Language and build settings

| Setting | Value | Why |
|---|---|---|
| Target framework | `net11.0` | [ADR-0003](../decisions/0003-dotnet-platform-and-assembly-layout.md) |
| `LangVersion` | `latest` | Use current C# features (collection expressions, primary constructors, generated regexes). |
| `Nullable` | `enable` | Nullability is part of every contract. No `!` without a comment explaining the invariant *(review)*. |
| `TreatWarningsAsErrors` | `true` | Warnings are never left to accumulate. |
| `AnalysisLevel` | `latest-recommended` | .NET quality and reliability analyzers. |
| `EnforceCodeStyleInBuild` | `true` | Style violations fail the build, not just the IDE. |
| `GenerateDocumentationFile` | `true` | Public APIs are documented (CS1591 is an error in `src/`). |
| `InvariantGlobalization` | `true` | Identical parsing and formatting on every OS and locale. |
| `Deterministic`, lock files | on | Reproducible builds ([ADR-0004](../decisions/0004-dependency-and-supply-chain-policy.md)). |

## Style (enforced by `.editorconfig`)

- File-scoped namespaces; `using` directives outside the namespace, `System` first; no unused usings (IDE0005).
- Always use braces. No `this.` qualification.
- Private fields `_camelCase`; private static readonly fields `PascalCase`.
- Explicit accessibility modifiers on all non-interface members.
- `readonly` fields wherever possible.
- `var` where the type is apparent; expression-bodied members only when they fit on one line.
- LF line endings, UTF-8, final newline, 4-space indentation (2 for JSON/YAML/XML).

## Design conventions *(review)*

- **Immutability first.** Domain values are `record`/`readonly record struct` types that validate in their
  constructor (see `Money`, `FindingCategory`, `Actor`). Aggregates such as `EngineeringTask` expose state
  read-only and change it only through methods that enforce invariants.
- **Make invalid states unrepresentable.** Prefer types and state machines over flags and comments. The task
  lifecycle table in `TaskLifecycle` is the single source of truth.
- **Fail closed.** When input is ambiguous, unsafe or unknown, reject it with a diagnostic; never guess. Every
  default must be the safe option.
- **No placeholder implementations.** Do not add commands, interfaces or methods that pretend to work. Unbuilt
  functionality either does not exist in the code or fails explicitly (`NotSupportedException`, exit code `4`, a
  `CFG0200`-style warning) and is documented as planned.
- **No speculative abstraction.** Introduce an interface when there is a second implementation or a trust
  boundary, not before. `Barc.Core` references no packages.
- **No hardcoded vendor data.** Model names, prices and capability values are configuration data
  ([ADR-0007](../decisions/0007-provider-integration-taxonomy.md)).
- **Untrusted input stays data.** Content from repositories, issues, tool output or models is never used to make
  security decisions without validation, and is never interpolated into commands or prompts without the
  documented isolation (see the [threat model](../security/threat-model.md)).

## Errors and diagnostics

- **Expected failures** (invalid input, unreadable file) are returned as results with diagnostics, not thrown.
  `ConfigurationLoader` returns a `ConfigurationLoadResult` with `ConfigurationDiagnostic`s.
- **Programming errors and invariant violations** throw: `ArgumentException` family for bad arguments,
  domain-specific exceptions such as `InvalidTaskTransitionException` for rule violations.
- Catch only specific exception types and only where you can add context or convert to a diagnostic
  (`catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)`).
- **Diagnostic codes are public contract.** New codes are added to `DiagnosticCodes` with an XML comment and
  documented in the [configuration reference](../operations/configuration-reference.md). Never reuse or
  renumber a code. Messages must say what is wrong *and* how to fix it, and must never echo a suspected secret.
- CLI exit codes live in `ExitCodes` and are documented in the [CLI reference](../reference/cli.md).

## Logging

- Use source-generated logging (`[LoggerMessage]` partial methods); the CA1848/CA1873 analyzers enforce it.
- Logs go to standard error. Standard output carries only command results.
- Never log secrets, tokens or full prompts; log untrusted values as bounded structured parameters, not as part of
  the message template ([ADR-0009](../decisions/0009-logging-telemetry-and-composition.md)).

## Async and cancellation

- Accept a `CancellationToken` on every asynchronous public method and pass it on (CA2016).
- `ConfigureAwait(false)` in library code (`src/Barc.Core`, `src/Barc.Configuration`); CA2007 is disabled because
  BARC has no synchronization context, but library code keeps the call for consistency.
- Use `TimeProvider` for time so tests are deterministic (see `TaskId.New`).

## Tests

- xUnit v3; one test class per unit of behavior, named `<Subject>Tests`.
- Test method names are sentences with underscores describing behavior:
  `Agents_cannot_authorize_their_own_plans`, `Unknown_keys_are_errors_with_location` (CA1707 is suppressed in tests).
- Test the contract, including failure paths and diagnostic codes, paths and locations.
- No mocking library; use small hand-written fakes ([ADR-0016](../decisions/0016-test-framework.md)).
- Security rules get explicit regression tests (see `YamlSecurityTests`).
- Tests must be deterministic: no network, no wall-clock dependence, no reliance on test order. Temporary files go
  in a per-test directory that is deleted on dispose.
