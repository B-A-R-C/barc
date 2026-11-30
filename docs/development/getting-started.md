# Getting started (development)

> **Status:** Applies to the bootstrap release 0.1.0-alpha. The solution builds, tests and runs `barc`
> locally; there is nothing to deploy yet.

## Prerequisites

| Tool | Version | Notes |
|---|---|---|
| .NET SDK | 11.0.100 or a later 11.0 feature band | Pinned in [`global.json`](../../global.json) with `rollForward: latestFeature`; previews are not allowed. |
| git | any recent version | Line endings are normalized to LF by `.gitattributes`. |
| IDE (optional) | Visual Studio 2026, JetBrains Rider, or VS Code with C# Dev Kit | Must support Microsoft.Testing.Platform test projects. |

Install the SDK from <https://dotnet.microsoft.com/download> or with the official install script:

```bash
curl -sSL https://dot.net/v1/dotnet-install.sh | bash -s -- --channel 11.0
```

Verify:

```bash
dotnet --list-sdks
```

## Clone, restore, build

```bash
git clone https://github.com/B-A-R-C/barc.git
```

```bash
cd barc
```

```bash
dotnet restore Barc.slnx --locked-mode
```

```bash
dotnet build Barc.slnx -c Release --no-restore
```

`--locked-mode` fails if the resolved package graph differs from the committed `packages.lock.json` files —
exactly what CI does ([ADR-0004](../decisions/0004-dependency-and-supply-chain-policy.md)). When you
intentionally change a package, run a normal `dotnet restore` to update the lock files and commit them.
Setting `CI=true` enables locked mode and `ContinuousIntegrationBuild` automatically.

Warnings are errors (`TreatWarningsAsErrors`), analyzers run at `latest-recommended`, and code style is
enforced during build (`EnforceCodeStyleInBuild`), so a build failure may be a style rule — read the diagnostic id.

## Test

Tests use xUnit v3 on Microsoft.Testing.Platform (MTP), opted into via `global.json`
([ADR-0016](../decisions/0016-test-framework.md)). With the .NET 11 SDK, the MTP form of `dotnet test` is used:

```bash
dotnet test --solution Barc.slnx -c Release
```

Run a single project or filter tests:

```bash
dotnet test --project tests/Barc.Configuration.Tests
```

```bash
dotnet test --project tests/Barc.Core.Tests --filter-method "*Agents_cannot_authorize*"
```

Test projects are executables, so you can also run one directly, e.g.
`tests/Barc.Core.Tests/bin/Debug/net11.0/Barc.Core.Tests --help`. Write a TRX report with
`--report-xunit-trx --results-directory artifacts/test-results` (as CI does).

Some tests read repository files (examples, schema, `.barc/config.yaml`); they locate the repository root by
searching upward for `Barc.slnx`, so run them from within a checkout.

## Format

```bash
dotnet format Barc.slnx --verify-no-changes
```

Drop `--verify-no-changes` to apply fixes. CI runs the verification on Linux.

## Run the CLI

```bash
dotnet run --project src/Barc.Cli -- --help
```

```bash
dotnet run --project src/Barc.Cli -- config validate --path examples/dotnet-library/.barc/config.yaml
```

The executable is named `barc` (`src/Barc.Cli/bin/<Configuration>/net11.0/barc`). See the
[CLI reference](../reference/cli.md).

## Debugging

- **VS Code:** open the folder, install C# Dev Kit, create a launch configuration of type `coreclr` for
  `src/Barc.Cli/bin/Debug/net11.0/barc.dll` with `args` such as `["config", "validate", "-p", "examples/minimal/.barc/config.yaml"]`
  and `cwd` set to the repository root. `.vscode/` is git-ignored except `extensions.json`.
- **Rider / Visual Studio:** open `Barc.slnx`, set `Barc.Cli` as the startup project and add program arguments
  in the run configuration. Tests appear in the test explorer.
- **Logs:** pass `--verbosity Debug` (or `-v Trace`) to see log messages on standard error.
- **In-process:** CLI tests call `BarcCli.RunAsync` directly with string writers; this is the quickest way to
  debug a command end to end ([`tests/Barc.Cli.Tests/CliTests.cs`](../../tests/Barc.Cli.Tests/CliTests.cs)).

## Common build problems

| Symptom | Cause | Fix |
|---|---|---|
| `A compatible .NET SDK was not found` / `Requested SDK version: 11.0.100` | No 11.0 SDK installed | Install the .NET 11 SDK. Do not edit `global.json` to an older SDK. |
| `NU1004` / `The packages lock file is inconsistent with the project dependencies` | Restoring in locked mode after changing package references | Run `dotnet restore` without `--locked-mode`, review and commit the lock file diff. |
| `Testing with VSTest target is no longer supported by Microsoft.Testing.Platform` | `global.json` test runner setting missing or an old SDK | Keep the `"test": { "runner": "Microsoft.Testing.Platform" }` entry; use `dotnet test --solution …`. |
| `IDE0005`, `IDE0161`, `CA…` errors | Style or analyzer rule (warnings are errors) | Fix the code; run `dotnet format`. Suppressions need a justification in review. |
| `EnableGenerateDocumentationFile` error | A project turned off `GenerateDocumentationFile` | Keep it enabled; it is required for IDE0005 at build time. |
| `CS1591` missing XML comment | Public member without documentation in a `src/` project | Add an XML doc comment. Test projects suppress CS1591. |
