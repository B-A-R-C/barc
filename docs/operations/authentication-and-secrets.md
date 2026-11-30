# Authentication and secrets

> **Status:** BARC 0.1 uses **no credentials** — it calls no provider and no platform API. This page documents
> the rules that apply today (no secrets in repository configuration) and the planned design
> ([BARC-051](../roadmap/tasks/BARC-051.md), [BARC-082](../roadmap/tasks/BARC-082.md)).

## Rules that apply today

- Repository configuration has **no field that accepts credentials**. Values that look like credentials are
  rejected with `CFG0010` ([configuration reference](configuration-reference.md#credential-like-values)).
- If a credential was ever committed, revoke and rotate it at the issuer. Deleting it from the file does not remove
  it from git history or forks.
- BARC's CI uses no secrets and a read-only `GITHUB_TOKEN`.

## Planned design

| Credential | Purpose | Where it lives | Where it must never be |
|---|---|---|---|
| AI provider API keys | Direct model API calls | Controller environment or secret store referenced by central policy | Repository, sandbox, logs, reports, prompts |
| GitHub App private key | Minting installation tokens | Publish job secret / operator secret store | Analysis job, sandbox |
| GitHub App installation token | Push branch, open PR, write checks | Publish job memory, minimum permissions per operation, short-lived | Sandbox, artifacts |
| `GITHUB_TOKEN` | Read-only repository access | Workflow | — (never used for publishing) |

Principles:

1. **Controller only.** Credentials exist only in the trusted controller process. The sandbox runner never
   receives them, through environment variables, files or arguments
   ([ADR-0002](../decisions/0002-modular-monolith-with-isolated-runner.md)).
2. **Least privilege and short lifetime.** GitHub access uses a GitHub App with installation tokens scoped to the
   operation; personal access tokens are not supported for publishing
   ([ADR-0013](../decisions/0013-github-authentication-and-privilege-split.md)).
3. **Indirection.** Central policy refers to credentials by environment variable *name* only
   (`credential: { env: ANTHROPIC_API_KEY }`, implemented in [BARC-013](../roadmap/tasks/BARC-013.md)). Any other
   credential form is a schema error, credential-like values anywhere in the policy are rejected, and error messages
   never echo values. Reading the variable and redacting it is [BARC-051](../roadmap/tasks/BARC-051.md).
4. **Redaction.** Secret values are registered with the logging pipeline and masked; secret scanning runs on
   change sets and outputs before they leave the sandbox ([BARC-079](../roadmap/tasks/BARC-079.md)).
5. **Billing is explicit.** Each provider declares its billing model; BARC never assumes subscription allowances,
   promotional credits or API credits are interchangeable ([ADR-0011](../decisions/0011-fail-closed-budget-enforcement.md)).
6. **Coding CLIs** that need a credential where they run will only be supported with a credential-injecting egress
   proxy, so the sandbox never holds the key ([BARC-108](../roadmap/tasks/BARC-108.md)).

Required GitHub App permissions will be listed here when [BARC-082](../roadmap/tasks/BARC-082.md) is implemented.
