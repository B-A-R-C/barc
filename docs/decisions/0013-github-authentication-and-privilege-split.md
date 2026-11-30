# ADR-0013: GitHub App authentication and a two-job privilege split

- Status: Accepted
- Date: 2026-11-30

## Context

GitHub offers the workflow `GITHUB_TOKEN`, personal access tokens and GitHub Apps. In GitHub Actions, every step
of a job can read that job's secrets and token. Pull requests from forks and `pull_request_target` workflows are
common sources of credential theft.

## Decision

1. **Authentication:** a GitHub App is the recommended identity for publishing. Installation tokens are
   short-lived and requested with the minimum permissions per operation (contents and pull requests write only
   for publishing; checks write for status). Personal access tokens are not supported for publishing.
   `GITHUB_TOKEN` may be used for read-only operations.
2. **Two-job split in Actions** (BARC-087):
   - *analysis/validation job*: no secrets except what central policy explicitly grants for provider calls via
     the controller; untrusted repository code runs only inside the sandbox; uploads a change set and report as
     artifacts;
   - *publish job*: holds the App credentials, never checks out or executes repository code, downloads the
     artifact, re-verifies the change set against policy and integrity hashes, then pushes and opens a PR.
3. **Event safety:** BARC never runs privileged steps on fork pull requests, never uses `pull_request_target`
   with a checkout of the PR head, ignores events authored by its own App identity (recursion guard), and uses
   concurrency groups and delivery ids to avoid duplicate runs (BARC-088).
4. Pull requests created with `GITHUB_TOKEN` do not trigger workflows; using an App identity means CI runs on BARC
   proposals as on any contributor's PR.

## Consequences

- Operators must create and install a GitHub App; documentation provides a manifest and permission list.
- The publish step cannot be influenced by code from the analyzed repository.

## Alternatives considered

- **`GITHUB_TOKEN` for publishing:** BARC PRs would not trigger CI, and permissions are per workflow, not per step.
- **Personal access tokens:** long-lived, tied to a person, over-privileged.
