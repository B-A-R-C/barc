---
id: BARC-082
title: "GitHub App authentication with least-privilege installation tokens"
milestone: M8
priority: critical
status: planned
dependencies: [BARC-051, BARC-081]
optional_dependencies: []
complexity: medium
risk: high
---

# BARC-082: GitHub App authentication with least-privilege installation tokens

Milestone: [M8 — GitHub Integration](../roadmap.md#m8)

## Problem statement

Publishing needs write access to repositories. ADR-0013 selects GitHub App authentication with short-lived,
minimally scoped installation tokens; personal access tokens and broad `GITHUB_TOKEN` usage are rejected.

## Objective

Implement GitHub App authentication in `Barc.Integrations.GitHub`: sign App JWTs from a private key supplied by
the controller environment, exchange them for installation tokens restricted to the target repository and the
minimum permissions per operation, and never expose keys or tokens to logs, reports or the sandbox.

## Detailed implementation requirements

1. New assembly `Barc.Integrations.GitHub` (ADR-0003) implementing credential acquisition for the port in
   [BARC-081](BARC-081.md).
2. Inputs from central policy / environment only: App id, installation id (or discovery by repository), private
   key via file path or secret source of [BARC-051](BARC-051.md). Never from repository configuration.
3. JWT: RS256 using `System.Security.Cryptography` (no JWT library), `iat` backdated slightly for clock skew,
   short `exp` (≤ 10 minutes; verify current limit against GitHub documentation).
4. Installation tokens requested per operation class with explicit `repositories` and `permissions` restriction
   (e.g. publishing: `contents: write`, `pull_requests: write`; status: `checks: write`; read-only:
   `contents: read`, `pull_requests: read`). Verify the token-scoping request format against current GitHub documentation.
5. Token cache in memory only, keyed by (installation, repository, permission set), refreshed before expiry;
   tokens are never written to disk, state store or artifacts.
6. Read-only operations may use the workflow `GITHUB_TOKEN` when configured; publishing never does.
7. HTTP: `HttpClient` with explicit base URL (configurable for GitHub Enterprise Server), user agent `barc/<version>`
   (no personal data), timeouts, and the shared resilience policy ([BARC-053](BARC-053.md)).
8. Redaction: register key material and tokens with the redactor; error messages from GitHub are sanitized.

## Relevant components

- `Barc.Integrations.GitHub` (new), `Barc.Core` secret abstractions from BARC-051.

## Proposed approach

Keep authentication as a `GitHubCredentialProvider` independent of the API client so it can be tested with a fake
HTTP handler and a generated test RSA key.

## Expected artifacts

- `GitHubAppJwtFactory`, `GitHubCredentialProvider`, permission-set definitions, configuration docs and an App
  manifest with the minimum permissions in `docs/integrations/github.md`.

## Acceptance criteria

- [ ] Generated JWTs verify with the public key and contain only the required claims.
- [ ] Token requests include repository and permission restrictions for every operation class (asserted on the fake HTTP handler).
- [ ] No token or key material appears in logs, exceptions or reports (redaction test with log capture).
- [ ] Publishing refuses to run with only a `GITHUB_TOKEN`.

## Required tests

- JWT construction and signature tests; clock-skew handling; token cache expiry and refresh; permission-set
  mapping; sanitized error handling for 401/403/404.

## Security considerations

The App private key is the most sensitive credential BARC handles: load it only in the privileged publish job
([BARC-087](BARC-087.md)), keep it in memory, and never pass it to child processes. Scope tokens to a single
repository so a compromised token cannot affect other installations.

## Documentation updates

- `docs/integrations/github.md` — App setup, permissions, manifest.
- `docs/operations/authentication-and-secrets.md` — key storage and rotation.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-051](BARC-051.md) — Provider credential handling: secret sources, redaction and isolation
  - [BARC-081](BARC-081.md) — Source control platform port
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
- The documented App permission list matches the permission sets in code (test reads both).
