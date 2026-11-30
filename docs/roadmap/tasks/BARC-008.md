---
id: BARC-008
title: "Repository consistency tests: task index, dependency graph and documentation links"
milestone: M0
priority: medium
status: done
dependencies: [BARC-007]
optional_dependencies: []
complexity: small
risk: low
---

# BARC-008: Repository consistency tests: task index, dependency graph and documentation links

Milestone: [M0 — Project Foundation](../roadmap.md#m0)

## Problem statement

Hand-maintained indexes and cross-links rot quickly; a roadmap whose dependencies are cyclic or point to missing tasks misleads contributors and agents.

## Objective

Add automated tests that keep the task index, task files and documentation links consistent.

## Detailed implementation requirements

1. Parse the YAML front matter of every `docs/roadmap/tasks/BARC-*.md`; validate required fields and allowed values.
2. Verify `docs/roadmap/tasks.json` matches the front matter exactly; regenerate it when `BARC_UPDATE_TASK_INDEX=1`.
3. Verify dependencies exist, are acyclic, never point to a later milestone (blocking ones), and that no task is `done` while a blocker is not.
4. Verify every task file contains all required sections.
5. Verify every relative Markdown link in the repository resolves to an existing file.

## Relevant components

`tests/Barc.Repository.Tests`.

## Proposed approach

Plain xUnit tests over files in the repository root, located via `Barc.slnx`.

## Expected artifacts

- `tests/Barc.Repository.Tests/*`
- `docs/roadmap/tasks.json`

## Acceptance criteria

- [x] Tests fail on a missing section, unknown dependency, cycle or broken link (verified by temporarily introducing each).
- [x] Tests pass on the current repository.

## Required tests

- `TaskIndexTests`, `DocumentationLinkTests`.

## Security considerations

None beyond reading repository files.

## Documentation updates

- `CONTRIBUTING.md` (how to update the index).

## Dependencies

- **Blocking** (must be done first):
  - [BARC-007](BARC-007.md) — Architecture documentation, ADRs, roadmap and task index
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
