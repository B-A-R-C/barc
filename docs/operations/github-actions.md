# GitHub Actions

> **Status:** Implemented: BARC's own CI workflow (build, format check, tests, validation of BARC's own
> configuration). Planned: a workflow that runs BARC against a repository
> ([BARC-087](../roadmap/tasks/BARC-087.md), [BARC-088](../roadmap/tasks/BARC-088.md)). The planned example below
> **does not work today**.

## What you can do today: validate configuration in CI

There is no published BARC package or action yet. A repository can validate its `.barc/config.yaml` by building
BARC from source in a read-only job:

```yaml
name: Validate BARC configuration
on:
  pull_request:
    paths: [".barc/**"]
permissions:
  contents: read
jobs:
  validate:
    runs-on: ubuntu-latest
    steps:
      # 1. Build BARC before the repository under test is checked out, so files in that repository
      #    (nuget.config, Directory.Build.props, global.json) cannot influence the build.
      - uses: actions/checkout@3d3c42e5aac5ba805825da76410c181273ba90b1 # v7.0.1
        with:
          repository: B-A-R-C/barc
          ref: main            # pin to a commit SHA for reproducibility
          path: barc-tool
          persist-credentials: false
      - uses: actions/setup-dotnet@0f4a354dd5547a28c70b7853dbd95d5b67886e73 # v6.1.0
        with:
          global-json-file: barc-tool/global.json
      - run: dotnet build barc-tool/src/Barc.Cli -c Release -p:RestoreLockedMode=true
      # 2. Check out the repository under test and validate its configuration. Nothing from it is executed.
      - uses: actions/checkout@3d3c42e5aac5ba805825da76410c181273ba90b1 # v7.0.1
        with:
          path: repo
          persist-credentials: false
      - run: dotnet barc-tool/src/Barc.Cli/bin/Release/net11.0/barc.dll config validate --path repo/.barc/config.yaml
```

Validation never executes anything from the repository, so it is safe on pull requests from forks with a
read-only token and no secrets. Exit code `1` fails the job on invalid configuration; warnings do not.

## BARC's own CI

[`.github/workflows/ci.yml`](../../.github/workflows/ci.yml) runs on pushes to `main`, pull requests and manual
dispatch:

- matrix `ubuntu-latest`, `windows-latest`, `macos-latest`, `fail-fast: false`, 20-minute timeout;
- `permissions: contents: read`, `persist-credentials: false`, no secrets, no `pull_request_target`;
- actions pinned to full commit SHAs, kept current by [Dependabot](../../.github/dependabot.yml);
- `dotnet restore --locked-mode`; `dotnet format --verify-no-changes` (Linux only); Release build; tests with
  xUnit TRX reports uploaded as artifacts (14-day retention); `barc config validate` on `.barc/config.yaml`;
- a concurrency group cancels superseded runs of the same branch or pull request.

Required status checks and branch protection are configured by maintainers ([BARC-009](../roadmap/tasks/BARC-009.md)).

## Planned: running BARC with a two-job privilege split

The design follows [ADR-0013](../decisions/0013-github-authentication-and-privilege-split.md) and
[GitHub integration](../integrations/github.md):

```mermaid
flowchart LR
  T[schedule / workflow_dispatch / trusted event] --> A
  subgraph A["Job 1: analyze-and-validate (no publish credentials)"]
    A1[BARC controller] --> A2[sandbox runner: build/test untrusted code]
    A1 --> A3[(artifact: change set + report + hashes)]
  end
  A3 --> P
  subgraph P["Job 2: publish (GitHub App credentials; never runs repository code)"]
    P1[download artifact] --> P2[re-verify policy + integrity] --> P3[push branch, open draft PR]
  end
```

**Illustrative only — the action, commands and inputs below do not exist yet:**

```yaml
# PLANNED (BARC-087). Not functional in BARC 0.1.
name: BARC
on:
  schedule: [{ cron: "17 3 * * 1" }]
  workflow_dispatch:
permissions:
  contents: read
concurrency:
  group: barc-${{ github.repository }}
  cancel-in-progress: false
jobs:
  analyze:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@<sha>
        with: { persist-credentials: false }
      - run: barc run --output artifacts/barc        # planned command
        env:
          BARC_POLICY_FILE: ${{ runner.temp }}/policy.yaml   # central policy, provisioned by the operator
      - uses: actions/upload-artifact@<sha>
        with: { name: barc-proposal, path: artifacts/barc }
  publish:
    needs: analyze
    runs-on: ubuntu-latest
    permissions:
      contents: read
    steps:
      - uses: actions/download-artifact@<sha>
        with: { name: barc-proposal, path: proposal }
      - run: barc publish --input proposal           # planned command; uses a GitHub App installation token
```

Safety rules the planned workflow will enforce:

- never run privileged steps for `pull_request` events from forks, and never combine `pull_request_target` with a
  checkout of the pull request head;
- ignore events authored by BARC's own App identity (recursion guard) and deduplicate deliveries
  ([BARC-088](../roadmap/tasks/BARC-088.md));
- the publish job never checks out or executes repository code;
- BARC configuration is read from the default branch, never from the pull request under evaluation.
