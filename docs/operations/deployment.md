# Deployment and execution

> **Status:** BARC 0.1 is used from source only. Packaged distribution is planned
> ([BARC-112](../roadmap/tasks/BARC-112.md)).

## Today: build and run from source

```bash
git clone https://github.com/B-A-R-C/barc.git
```

```bash
cd barc && dotnet build -c Release
```

```bash
dotnet run --project src/Barc.Cli -c Release --no-build -- config validate --path /path/to/repo/.barc/config.yaml
```

Alternatively run the built executable directly: `src/Barc.Cli/bin/Release/net11.0/barc`. It requires the .NET 11
runtime. A self-contained, single-file binary can be produced with standard `dotnet publish` options, but such
builds are not tested or supported yet.

Supported platforms: Linux (primary, x64), Windows and macOS (built and tested in CI). Nothing in 0.1 needs network
access, elevated privileges or persistent storage.

## Planned distribution

| Form | Use | Task |
|---|---|---|
| .NET tool (`dotnet tool install`) | Local use and CI with an SDK present | [BARC-112](../roadmap/tasks/BARC-112.md) |
| Container image | CI and self-hosted runners; base for the sandbox runner image | [BARC-112](../roadmap/tasks/BARC-112.md), [BARC-071](../roadmap/tasks/BARC-071.md) |
| GitHub Action | Two-job workflow ([GitHub Actions](github-actions.md)) | [BARC-087](../roadmap/tasks/BARC-087.md), [BARC-112](../roadmap/tasks/BARC-112.md) |

All release artifacts will carry an SBOM, signatures and provenance attestations
([BARC-105](../roadmap/tasks/BARC-105.md)).

## Planned execution modes

- **Local:** a developer runs analysis or a dry run against a working copy; nothing is published.
- **CI:** scheduled or manually dispatched runs in GitHub Actions with the two-job privilege split.
- **Self-hosted controller:** an operator runs BARC on infrastructure they control, with durable state storage
  (see the open question in [ADR-0014](../decisions/0014-persistence-strategy.md)).

In every mode, untrusted repository code runs only in the sandbox runner, which requires a container runtime
(rootless Docker or Podman, planned in [BARC-071](../roadmap/tasks/BARC-071.md)). A hosted CI runner alone is not
considered sufficient isolation ([threat model](../security/threat-model.md)).
