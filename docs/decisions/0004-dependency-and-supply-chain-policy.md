# ADR-0004: Dependency and supply-chain policy

- Status: Accepted
- Date: 2026-11-30

## Context

BARC will hold credentials capable of spending money and writing to repositories. A compromised dependency or
build action would be a direct path to those credentials. BARC also defends *other* repositories against
dependency poisoning, so its own practices must be exemplary.

## Decision

1. **Minimal dependencies.** Every runtime package must be justified in `Directory.Packages.props` and approved
   in review. Prefer the BCL. Current runtime dependencies: YamlDotNet, System.CommandLine,
   Microsoft.Extensions.Logging(.Console). Test-only: xunit.v3, JsonSchema.Net.
2. **Central package management** with transitive pinning (`Directory.Packages.props`).
3. **Lock files** (`packages.lock.json`) are committed; CI restores with `--locked-mode`, so any change in the
   resolved graph must be reviewed as a diff.
4. **Package source mapping** (`nuget.config`) restricts all packages to nuget.org, preventing dependency
   confusion if additional feeds are configured on a machine.
5. **GitHub Actions are pinned to full commit SHAs** with the version in a comment; Dependabot proposes updates.
6. **Workflows run with `permissions: contents: read`** unless a job needs more, and never check out untrusted
   code in a privileged context (see ADR-0013).
7. Release artifacts will carry an SBOM, signatures and provenance attestations (task BARC-105).

## Consequences

- Dependency updates are explicit, reviewable events.
- Slightly more friction when adding packages; this is intentional.

## Alternatives considered

- **Floating versions / no lock files:** non-reproducible builds and silent dependency drift.
- **Vendoring dependencies:** high maintenance cost, hides updates; lock files give most of the benefit.
