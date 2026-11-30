# ADR-0017: Protect git control files at any depth

- Status: Accepted (amends the protected-path list in [ADR-0006](0006-central-policy-precedence.md))
- Date: 2026-11-30

## Context

ADR-0006 lists the built-in protected paths as `.barc/**`, `.github/**`, `.git/**`, `.gitmodules` and
`.gitattributes`. When BARC-011 gave path patterns precise semantics, a pattern without `**/` turned out to match
only at the repository root. Two git control files are significant below the root as well:

- `.gitattributes` applies to its directory and below. A nested file can change line-ending conversion, diff and
  merge drivers, and `filter` attributes that run configured programs during checkout.
- A nested `.git` directory turns a subdirectory into an embedded repository with its own configuration and hooks.

## Decision

The built-in protected paths are:

```text
.barc/**   .github/**   **/.git/**   .gitmodules   **/.gitattributes
```

The list lives in one place, `Barc.Core.Paths.ProtectedPaths`, and every component uses it through
`WritablePathPolicy` (protected > forbidden > allowed). `.gitmodules` stays root-only because git only reads it
there. `.barc/**` and `.github/**` stay root-only because BARC and GitHub only read them there.

## Consequences

- Strictly more restrictive than ADR-0006; no configuration that was accepted for writing protected files
  existed, so nothing that worked before stops working.
- Repositories that want BARC to edit a nested `.gitattributes` must do so themselves.

## Alternatives considered

- **Keep root-only protection:** leaves nested `filter` and embedded-repository vectors open.
