---
id: BARC-105
title: "Release supply chain: SBOM, signed artifacts and provenance attestations"
milestone: M11
priority: high
status: planned
dependencies: [BARC-087]
optional_dependencies: [BARC-009]
complexity: medium
risk: medium
---

# BARC-105: Release supply chain: SBOM, signed artifacts and provenance attestations

Milestone: [M11 — Production Hardening](../roadmap.md#m11)

## Problem statement

BARC holds powerful credentials; users must be able to verify that the binary or action they run was built from
reviewed source by BARC's CI. Unsigned, unattested releases make supply-chain attacks on BARC users easy.

## Objective

Produce reproducible, signed release artifacts with an SBOM and build provenance attestations, verifiable by users
with documented commands.

## Detailed implementation requirements

1. Release workflow triggered by signed tags `v*`, running on GitHub-hosted runners with minimal permissions
   (`contents: write` only in the release job, `id-token: write` only for attestation).
2. Build deterministically (`ContinuousIntegrationBuild`, locked restore) and verify reproducibility by building twice
   and comparing hashes for framework-dependent artifacts.
3. Generate an SBOM (SPDX or CycloneDX) for each artifact; choose tooling in the task and document the choice.
4. Produce provenance attestations using GitHub's artifact attestation mechanism (verify current documentation at
   implementation time) and sign NuGet packages / container images where the ecosystem supports it.
5. Publish SHA-256 checksums.
6. Document verification for users (e.g. `gh attestation verify`, checksum verification) in
   `docs/operations/deployment.md`.
7. Release job never executes untrusted code and has no access to provider credentials.

## Relevant components

- `.github/workflows/release.yml` (new), build properties in `Directory.Build.props`, packaging tasks
  ([BARC-087](BARC-087.md), [BARC-112](BARC-112.md)).

## Proposed approach

Prefer platform-native attestation and signing over custom key management; keep keys out of the repository.

## Expected artifacts

- Release workflow, SBOM generation step, verification documentation, a dry-run release on a test tag.

## Acceptance criteria

- [ ] A test release produces artifacts, checksums, SBOMs and attestations.
- [ ] Verification commands in the docs succeed against the test release.
- [ ] Two independent builds of the same tag produce identical hashes for framework-dependent artifacts (or documented,
      justified differences).
- [ ] Workflow permissions are least-privilege and actions are SHA-pinned.

## Required tests

- Workflow lint (e.g. actionlint) in CI; scripted verification step in the release dry run.

## Security considerations

- Tag protection and required reviews for release workflow changes ([BARC-009](BARC-009.md) settings).

## Documentation updates

- `docs/operations/deployment.md` (verifying releases).
- `docs/governance/release-and-versioning.md` (release process).
- `SECURITY.md` (supply-chain statement).

## Dependencies

- **Blocking** (must be done first):
  - [BARC-087](BARC-087.md) — GitHub Actions packaging with a two-job privilege split
- **Optional** (useful, not required):
  - [BARC-009](BARC-009.md) — Configure repository protections: branch protection, required checks, CODEOWNERS, private vulnerability reporting

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
