# ADR-0005: Repository configuration format, location and evolution

- Status: Accepted
- Date: 2026-11-30

## Context

Repositories need to declare what BARC may do: capabilities, budgets, writable paths, commands, risk rules and
review requirements. The configuration is written by humans, reviewed in pull requests and — critically — is
**untrusted input**, because it lives in the repository BARC maintains and can be changed by anyone with write
access or by a malicious pull request.

## Decision

1. **Location:** `.barc/config.yaml` at the repository root. Explicit task definitions live in
   `.barc/tasks/*.yaml` (BARC-012). The `.barc/` directory is a protected path BARC never modifies.
2. **Format:** YAML (familiar from CI systems, supports comments) restricted to a safe subset:
   no anchors/aliases/merge keys, no explicit tags, no duplicate keys, a single document, bounded depth and size.
3. **Keys:** `snake_case`; identifiers and enumerated values: lowercase `kebab-case`.
4. **Strictness:** unknown keys are errors. A misspelled security setting (`forbiden_paths`) must never be
   silently ignored.
5. **Versioning:** a required integer `schema_version`. Within a version, only backward-compatible additions
   are allowed (new optional keys with safe defaults). Anything else requires a new version; BARC supports at
   least the current and previous version and provides `barc config migrate` (BARC-016).
6. **Commands are argument vectors** (`run: [dotnet, test]`), never shell strings.
7. **No secrets:** there is no field that accepts credentials, and values resembling credentials are rejected.
8. **Schema:** a JSON Schema per version in `schemas/` for editor support, kept consistent with the validator by
   tests. The validator is authoritative; semantic rules live only in code.
9. **Defaults are safe:** everything that can modify a repository or spend money is off or zero by default.

## Consequences

- Strictness means a configuration written for a newer minor feature set fails on an older BARC with a clear
  error instead of being misread. The `schema_version` and documentation of the BARC version that introduced each
  key mitigate this.
- YAML's well-known pitfalls (Norway problem, implicit typing) are reduced by schema-bound deserialization:
  booleans and numbers are only accepted where the schema expects them.

## Alternatives considered

- **JSON:** no comments, poor ergonomics for hand-written policy.
- **TOML:** good fit, but less familiar in the CI ecosystem and deep nesting is awkward.
- **Repository root file (`barc.yaml`)** or **`.github/barc.yml`**: a dedicated directory groups configuration
  and task definitions and is independent of any single platform.
- **Lenient parsing (ignore unknown keys):** rejected for the security reason above.
