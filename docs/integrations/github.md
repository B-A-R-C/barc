# GitHub integration

> **Status:** Implemented in 0.1: BARC's *own* CI workflow (`.github/workflows/ci.yml`) following the practices
> below. The BARC GitHub integration itself — App authentication, branches, pull requests, checks, events — is
> planned (M8). GitHub is the first supported platform, behind a provider-neutral port
> ([BARC-081](../roadmap/tasks/BARC-081.md)), so GitLab, Azure DevOps and others can follow.

Decision: [ADR-0013](../decisions/0013-github-authentication-and-privilege-split.md).

## 1. Identity and permissions

| Option | Verdict | Reason |
|---|---|---|
| GitHub App installation tokens | **Recommended for publishing** | Short-lived (expire within about an hour), scoped per installation and per token request, distinct bot identity, PRs trigger CI |
| Workflow `GITHUB_TOKEN` | Read-only operations only | Permissions are per job; PRs it creates do not trigger workflows |
| Personal access tokens | Not supported for publishing | Long-lived, tied to a person, typically over-privileged |

Minimum App permissions (verify names against current GitHub documentation at implementation time):

| Permission | Level | Used for |
|---|---|---|
| Contents | Read & write | Create `barc/*` branches and commits |
| Pull requests | Read & write | Open and update draft PRs |
| Checks | Read & write | Report check runs (optional) |
| Issues | Read & write | Optional approval requests and findings (BARC-089) |
| Metadata | Read | Required by GitHub |
| **Workflows** | **Not granted** | BARC must never modify `.github/workflows` |
| Administration | Not granted | — |

Tokens are requested per operation with the narrowest permission subset the API allows
([BARC-082](../roadmap/tasks/BARC-082.md)).

## 2. Workflow architecture (planned, BARC-087)

```mermaid
flowchart LR
  subgraph J1["Job 1: analyze-and-validate (no platform write credentials)"]
    A[checkout default branch<br/>persist-credentials: false] --> B[barc run<br/>controller + sandbox]
    B --> C[upload artifact:<br/>change set + report + hashes]
  end
  subgraph J2["Job 2: publish (App credentials, never runs repo code)"]
    D[download artifact] --> E[barc publish:<br/>re-verify policy and hashes]
    E --> F[push barc/* branch,<br/>open/update draft PR]
  end
  C --> D
```

- Job 1 receives provider credentials only through central policy and only the controller process reads them; the
  sandbox gets none.
- Job 2 does not check out or execute repository code. It recomputes the change-set policy check from the artifact
  and the default branch, so a compromised Job 1 cannot widen what is published.

## 3. Triggers

| Trigger | Use | Safety rules |
|---|---|---|
| `schedule` | Proactive discovery | Runs on default branch only |
| `workflow_dispatch` | Manual runs and task approval | Restricted to users with write access by GitHub |
| `workflow_run` (CI completed, failure) | Reactive investigation | Only for runs on the default branch; never on fork PR runs |
| `issues` (labeled) | Manual engineering requests | Label applied by a writer; issue text is untrusted content |
| `pull_request` from forks | **Not used** for BARC runs | No secrets, no privileged steps |
| `pull_request_target` | **Never** with a checkout of the PR head | Classic credential-theft vector |

**Recursion and duplicates** ([BARC-088](../roadmap/tasks/BARC-088.md)): ignore events whose actor is BARC's App;
concurrency group per repository and run type; deduplicate by delivery/run id; BARC branches are excluded from
BARC triggers.

## 4. Pull requests

- Branch: `<branch_prefix><task-id-short>-<slug>`; never force-push over commits BARC did not author.
- Draft by default; labels from configuration; body contains objective, findings with evidence, plan summary,
  validation results table, risk classification and reasons, cost (estimated/reported, labeled), and a
  provenance block. Commit trailers: `Barc-Task:`, `Barc-Fingerprint:`, `Barc-Run:`.
- `pull_requests.max_open` limits concurrent proposals.
- Outcome reconciliation ([BARC-086](../roadmap/tasks/BARC-086.md)): merged → `Completed` (actor: External),
  closed unmerged → `Rejected` with fingerprints remembered; new commits by humans on the branch → BARC stops
  updating that PR.

## 5. Practices already applied to BARC's own CI [0.1]

- `permissions: contents: read` at workflow level; no secrets used.
- Actions pinned to full commit SHAs with version comments; Dependabot updates them.
- `actions/checkout` with `persist-credentials: false`.
- Locked NuGet restore; concurrency group cancels superseded runs.
- No `pull_request_target`.

## 6. Other platforms

The platform port models repositories, refs, change proposals (PR/MR), checks/statuses, issues and events
without GitHub-specific types. GitLab and Azure DevOps adapters are candidates after 1.0; contributions should
start with an ADR describing identity, token scoping and event-safety equivalents.
