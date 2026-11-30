# Release strategy, versioning and compatibility

> **Status:** Policy in effect. No release has been published yet; the current version is `0.1.0-alpha.0`
> (single source: `VersionPrefix`/`VersionSuffix` in [`Directory.Build.props`](../../Directory.Build.props)).

## Versioning

BARC follows [Semantic Versioning 2.0.0](https://semver.org/spec/v2.0.0.html): `MAJOR.MINOR.PATCH[-prerelease][+build]`.
Build metadata carries the source revision.

### Before 1.0

- `0.MINOR` releases correspond to roadmap milestones:

  | Version | Content |
  |---|---|
  | 0.1 | M0 — project foundation (configuration validation, CLI skeleton) |
  | 0.2 | M1 + M2 — policy, CLI contract, persistence, audit |
  | 0.3 | M3 + M4 — deterministic analysis, budget accounting |
  | 0.4 | M5 + M6 — providers, AI-assisted discovery and planning reports (no code changes) |
  | 0.5 | M7 + M8 — sandboxed execution, validation, draft pull requests (**MVP**) |
  | 0.6 | M9 — autonomous operation and budget-aware scheduling |
  | 0.7 | M10 — review integrations |
  | 0.9 | M11 — production hardening (release candidate line) |
  | 1.0 | M12 — first stable release |

  See the [roadmap](../roadmap/roadmap.md).
- A minor release **may** contain breaking changes. Every breaking change is listed under a "Breaking" heading in
  the [changelog](../../CHANGELOG.md) with migration instructions.
- Pre-releases (`-alpha.N`, `-beta.N`, `-rc.N`) carry no compatibility promise between each other.

### From 1.0

- **MAJOR:** incompatible changes to a public surface (below).
- **MINOR:** backward-compatible features, new diagnostic codes, new optional configuration keys.
- **PATCH:** backward-compatible fixes, including security fixes.

## Public surfaces and compatibility policy

| Surface | Compatibility rule |
|---|---|
| Configuration schema (`schema_version`) | Within a schema version only additive, optional keys with safe defaults. Incompatible changes require a new schema version. BARC supports the current and the previous schema version and offers a migration command ([BARC-016](../roadmap/tasks/BARC-016.md)). |
| Diagnostic codes (`CFGnnnn`, future families) | Never reused or renumbered. Severity may become stricter only in a MINOR release with a changelog note; a warning becoming an error that rejects previously valid configuration is a breaking change. |
| CLI commands, options, exit codes | Exit code meanings never change. Removing or renaming a command or option is breaking; it is deprecated first (see below). Human-readable text is **not** a stable surface. |
| JSON outputs and reports | Each document has a `schema_version`. Adding fields is compatible; removing, renaming or changing the type of a field requires a new document version. Consumers must ignore unknown fields. |
| Extension contracts (analyzers, providers, platforms, review, sandbox) | Unstable before 1.0; frozen at 1.0 ([BARC-111](../roadmap/tasks/BARC-111.md)) and versioned with MAJOR thereafter. |
| .NET library APIs (`Barc.*` assemblies) | Not a supported surface before 1.0; BARC is an application, not a library. |
| Security behavior | Security fixes may tighten validation in a PATCH release even if this rejects previously accepted input; such changes are called out in the changelog and advisory. |

## Deprecation

1. A deprecated feature produces a warning (diagnostic or CLI message) naming its replacement and the earliest
   version in which it may be removed.
2. After 1.0, deprecated features are kept for at least one MINOR release and six months, whichever is longer.
3. Security-motivated removals may skip the deprecation period.

## Release process (planned with [BARC-112](../roadmap/tasks/BARC-112.md))

1. All milestone tasks in scope are `done` with verified acceptance criteria; `IMPLEMENTATION_STATUS.md` is current.
2. CI is green on all platforms from a tagged commit on `main`; tags are `vX.Y.Z[-pre]` and signed.
3. The changelog `[Unreleased]` section becomes the release section.
4. Artifacts (.NET tool, container image, action) are built in CI from the tag, with SBOM, signatures and provenance
   attestations ([BARC-105](../roadmap/tasks/BARC-105.md)). Nothing is built on a developer machine.
5. A GitHub release links the changelog, verification instructions and known limitations.

## Support policy

- Before 1.0: only the latest pre-release receives fixes ([security policy](../../SECURITY.md)).
- From 1.0: the latest MINOR of the current MAJOR receives fixes; the previous MAJOR receives security fixes for
  six months after a new MAJOR.
- Platform: BARC targets the .NET release in use at the time of release; 1.0 is planned on an LTS release
  ([ADR-0003](../decisions/0003-dotnet-platform-and-assembly-layout.md)). Dropping a .NET version is a MINOR change
  announced in the changelog.
