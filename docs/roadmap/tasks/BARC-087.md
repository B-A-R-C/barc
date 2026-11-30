---
id: BARC-087
title: "GitHub Actions packaging with a two-job privilege split"
milestone: M8
priority: critical
status: planned
dependencies: [BARC-080, BARC-084]
optional_dependencies: [BARC-085]
complexity: large
risk: high
---

# BARC-087: GitHub Actions packaging with a two-job privilege split

Milestone: [M8 — GitHub Integration](../roadmap.md#m8)

## Problem statement

In GitHub Actions, every step of a job can read that job's secrets (ADR-0013). If BARC's App key were present in
the job that runs untrusted repository code, sandbox escapes or misconfiguration would expose it. BARC needs a
packaged workflow that separates unprivileged analysis/validation from privileged publishing.

## Objective

Ship a reusable GitHub Actions workflow (and supporting composite action) that runs BARC in two jobs: an
*execute* job without publishing credentials that produces signed-off artifacts, and a *publish* job that holds
App credentials, never checks out or executes repository code, verifies the artifacts and publishes.

## Detailed implementation requirements

1. `.github/workflows/barc.yml` as a reusable workflow (`workflow_call`) with inputs (run type, task id,
   policy file path) and secrets (provider keys for the execute job only if the operator chooses in-job providers;
   App key for the publish job only). Verify reusable-workflow secret scoping against current GitHub documentation.
2. Execute job: `permissions: contents: read`; checkout with `persist-credentials: false`; runs `barc` controller
   which starts the sandbox ([BARC-071](BARC-071.md)); produces artifact `barc-result-<run-id>` containing change set,
   validation result, report and a manifest with SHA-256 of every file.
3. Publish job: `needs: execute`; `permissions` limited to what the App token does not cover (ideally none
   beyond `contents: read` for artifacts); no `actions/checkout`; downloads the artifact; runs
   `barc publish --artifact <dir>` which verifies manifest hashes, re-loads effective policy from the default
   branch via API at the baseline commit, re-evaluates the change set ([BARC-083](BARC-083.md)), then publishes and
   reports status ([BARC-084](BARC-084.md), [BARC-085](BARC-085.md)).
4. Triggers supported in the template: `schedule`, `workflow_dispatch`, and selected events handled by
   [BARC-088](BARC-088.md); never `pull_request_target` with head checkout.
5. All third-party actions pinned by full commit SHA; `concurrency` group per repository and run type with
   `cancel-in-progress: false` for publish.
6. The `barc publish` command refuses to run if a workspace checkout is present in the current directory
   (heuristic: `.git` directory) unless `--allow-checkout` is passed for local testing.
7. Example caller workflow in `examples/github-actions/barc.yml` and documentation of required secrets.

## Relevant components

- `.github/workflows/barc.yml`, `Barc.Cli` (`publish` command), `Barc.Integrations.GitHub`.

## Proposed approach

Keep YAML minimal and push logic into the CLI so it is testable; add workflow linting (e.g. `actionlint`, pinned)
in CI. The artifact manifest is the integrity contract between jobs.

## Expected artifacts

- Reusable workflow, composite setup action (installs pinned `barc` version), `barc publish`, example caller,
  documentation of the job split with a Mermaid diagram.

## Acceptance criteria

- [ ] The execute job's environment contains no App key (workflow test using a dry-run mode that prints secret *names* available).
- [ ] The publish job contains no checkout step and executes no repository code (static check on workflow YAML in CI).
- [ ] Artifact tampering (modified file after manifest) is detected by `barc publish` and nothing is published.
- [ ] All actions referenced in the workflow are pinned by SHA (CI check).
- [ ] An end-to-end run on a test repository opens a draft PR with passing `barc/validation` status.
- [ ] The publish job recomputes the change set's SHA-256 and refuses to publish if it differs from the `change_set_sha256` recorded in the validation results.

## Required tests

- Unit tests for manifest creation/verification; CLI tests for `barc publish` refusal paths; workflow static checks
  (no checkout in publish, permissions blocks present, SHA pinning); a documented manual end-to-end test on a sandbox repository.

## Security considerations

Artifacts can be produced by a compromised execute job; the publish job must therefore rely only on its own
verification and policy evaluation, never on flags in the artifact. Provider keys in the execute job remain a
residual risk when providers are called from CI: document the preferred deployment where the controller (with
provider keys) runs outside the job that hosts the sandbox, or uses a credential-injecting proxy ([BARC-108](BARC-108.md)).

## Documentation updates

- `docs/operations/github-actions.md` — workflow usage, secrets, job split diagram.
- `docs/integrations/github.md` — privilege split rationale.
- `docs/security/threat-model.md` — CI trust boundaries.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-080](BARC-080.md) — barc execute: run an authorized plan locally and emit a patch
  - [BARC-084](BARC-084.md) — Draft pull request creation and update with structured evidence
- **Optional** (useful, not required):
  - [BARC-085](BARC-085.md) — Check runs and status reporting

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
- The workflow static checks run in BARC's own CI.
