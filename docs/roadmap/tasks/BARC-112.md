---
id: BARC-112
title: "Distribution: .NET tool, container image and GitHub Action release"
milestone: M12
priority: high
status: planned
dependencies: [BARC-105, BARC-111]
optional_dependencies: []
complexity: medium
risk: medium
---

# BARC-112: Distribution: .NET tool, container image and GitHub Action release

Milestone: [M12 — First Stable Release](../roadmap.md#m12)

## Problem statement

Users need supported ways to obtain and run BARC: as a .NET tool for local use, as a container image for isolated
execution, and as a GitHub Action for CI integration — all produced by the attested release pipeline.

## Objective

Publish BARC through these three channels from the release workflow ([BARC-105](BARC-105.md)), with consistent
versions and verification instructions.

## Detailed implementation requirements

1. **.NET tool:** pack `Barc.Cli` as a tool (`dotnet tool install --global barc` — confirm package id availability
   and ownership before 1.0), with `PackAsTool`, README and license metadata.
2. **Container image:** minimal base image (chiseled/distroless where available), non-root user, controller only;
   the sandbox runner image is separate and has no credentials or controller binaries.
3. **GitHub Action:** composite or container action wrapping the two-job split from [BARC-087](BARC-087.md);
   referenced by tag and by full SHA in documentation examples.
4. All artifacts carry the same version from `Directory.Build.props`; checksums, SBOMs and attestations attached.
5. Smoke tests per channel run in the release workflow: `barc version --json`, `barc config validate` on the
   minimal example.
6. Document supported platforms (Linux x64/arm64 first; Windows/macOS for the .NET tool) based on what CI tests.

## Relevant components

- `src/Barc.Cli/Barc.Cli.csproj` packaging properties, `Dockerfile`s, action definition, release workflow.

## Proposed approach

Build once, package many: all channels consume the same compiled output from one job, so attestations cover what
users run.

## Expected artifacts

- Package metadata, container definitions, action definition, release smoke tests, installation docs.

## Acceptance criteria

- [ ] A release candidate is installable via each channel and passes smoke tests.
- [ ] Container images run as non-root and contain no build tools or secrets (image inspection test).
- [ ] Each channel's artifact has verifiable provenance.
- [ ] Installation docs list exact commands for each channel.

## Required tests

- Release smoke tests; image content inspection; action example workflow run on a test repository.

## Security considerations

- Package id and registry namespace ownership are secured before publishing (typosquatting risk).

## Documentation updates

- `README.md` (installation), `docs/operations/deployment.md`, `docs/operations/github-actions.md`.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-105](BARC-105.md) — Release supply chain: SBOM, signed artifacts and provenance attestations
  - [BARC-111](BARC-111.md) — Public surface freeze: configuration, CLI, report formats and extension contracts
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
- Package id and container registry namespace decisions are recorded in `IMPLEMENTATION_STATUS.md` as resolved.
