# ADR-0006: Central policy precedence: repository configuration can only narrow

- Status: Accepted; protected-path list amended by [ADR-0017](0017-protect-git-control-files-at-any-depth.md)
- Date: 2026-11-30

## Context

Repository configuration is untrusted (ADR-0005). If it could grant capabilities, raise budgets, enable network
access or relax review requirements, then anyone able to change the repository — including a malicious pull
request that BARC itself analyzes — could escalate BARC's authority.

## Decision

1. BARC evaluates an **effective policy** = *built-in invariants* ∩ *central (operator) policy* ∩ *repository
   configuration*. Each layer can only restrict the previous one.
2. **Built-in invariants** are compiled into BARC and cannot be configured: protected paths (`.barc/**`,
   `.github/**`, `.git/**`, `.gitmodules`, `.gitattributes`); high and critical risk always require human
   authorization; agents never authorize or accept their own work; no automatic merge (ADR-0012); unknown cost
   means no spend (ADR-0011).
3. **Central policy** is supplied by the operator outside the repository (a file passed to the controller, or
   environment of the trusted job) and holds: provider credentials references, model allowlists and tier
   mappings, price tables, organization budgets, network allowlists, maximum autonomy levels.
4. For every numeric limit the effective value is the minimum; for every allowlist the intersection; for every
   boolean permission the logical AND.
5. Configuration is read from the **default branch at the analyzed commit**, never from a pull request branch,
   so a proposal cannot change the policy it is evaluated under.
6. `barc config explain` (BARC-015) shows each effective value and which layer determined it.

## Consequences

- Repository owners can always make BARC *more* conservative without operator involvement.
- Operators keep control of spending and network access across repositories.
- Without a central policy file, BARC uses conservative built-in defaults (no providers usable, no network).

## Alternatives considered

- **Repository configuration as the sole source:** simplest, but makes every repository writer a BARC
  administrator.
- **Central policy only:** prevents repositories from expressing their own stricter needs and conventions.
