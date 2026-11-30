---
id: BARC-083
title: "Branch and commit publishing with provenance trailers"
milestone: M8
priority: high
status: planned
dependencies: [BARC-075, BARC-082]
optional_dependencies: []
complexity: medium
risk: high
---

# BARC-083: Branch and commit publishing with provenance trailers

Milestone: [M8 — GitHub Integration](../roadmap.md#m8)

## Problem statement

A validated change set must become a branch with commits on the platform, attributable to BARC and to the task
and findings that produced it, so that reviewers know its origin and BARC can reconcile state later even if its
store is lost (ADR-0014).

## Objective

Publish a verified change set as a new branch and commit through the platform port, with provenance trailers and
integrity verification, without executing any repository code in the publishing context.

## Detailed implementation requirements

1. Input: change-set artifact + integrity hash ([BARC-075](BARC-075.md)), task id, fingerprints, baseline SHA.
2. Before publishing: recompute the hash, re-evaluate change-set policy against the effective policy loaded from
   the default branch at the baseline commit, and verify the base branch head; if the base moved, check that the
   change applies cleanly (via platform API tree creation) or mark the task `Blocked` (`stale_base`).
3. Branch name: `<pull_requests.branch_prefix><task-short-id>-<slug>`; refuse to overwrite existing non-BARC branches;
   updating an existing BARC branch requires the same task id.
4. Commit creation via the Git Data API (blobs → tree → commit → ref) so the publish job needs no checkout and runs
   no git hooks or filters; verify exact endpoints against current GitHub documentation.
5. Commit message: conventional summary line + body + trailers `Barc-Task: <task-id>`, `Barc-Fingerprint: <fp>`
   (one per finding), `Barc-Run: <run-id>`, `Barc-Change-Set: sha256:<hash>`.
6. Commits are authored by the App identity; commit signing follows GitHub's handling for API-created commits by
   Apps (verify current behavior and document it).
7. Idempotent: repeating the publish for the same change-set hash returns the existing branch/commit.

## Relevant components

- `Barc.Integrations.GitHub` publisher; platform port ([BARC-081](BARC-081.md)); credentials ([BARC-082](BARC-082.md)).

## Proposed approach

Implement a neutral `ChangeSetPublisher` in `Barc.Core.Platforms` (verification, naming, trailers) and a GitHub
adapter for the API calls, tested against `InMemoryPlatform` and a fake HTTP handler.

## Expected artifacts

- `ChangeSetPublisher`, trailer formatter/parser, GitHub Git Data adapter.

## Acceptance criteria

- [ ] A tampered change-set artifact (hash mismatch) is refused before any API call.
- [ ] A change set that violates current policy (e.g. touches `.github/**`) is refused in the publish step even if it passed earlier.
- [ ] Trailers are present and parseable by the reconciliation parser.
- [ ] Publishing twice yields one branch and one commit.
- [ ] Existing branches not created by BARC are never overwritten.

## Required tests

- Verification tests (hash, policy, stale base); trailer round trip; idempotency; branch collision handling with the in-memory platform and fake HTTP.

## Security considerations

The publish context holds write credentials and must treat the artifact as untrusted: verify, re-evaluate
policy, never execute, never check out. Branch protection on the default branch remains the ultimate guard;
BARC never pushes to the default branch.

## Documentation updates

- `docs/integrations/github.md` — publishing flow and trailers.
- `docs/architecture/persistence-and-recovery.md` — trailers as reconciliation source.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-075](BARC-075.md) — Change-set extraction and policy enforcement on the actual diff
  - [BARC-082](BARC-082.md) — GitHub App authentication with least-privilege installation tokens
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
- A test asserts BARC never targets the repository's default branch ref when pushing.
