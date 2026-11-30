---
id: BARC-007
title: "Architecture documentation, ADRs, roadmap and task index"
milestone: M0
priority: high
status: done
dependencies: [BARC-001]
optional_dependencies: []
complexity: large
risk: low
---

# BARC-007: Architecture documentation, ADRs, roadmap and task index

Milestone: [M0 — Project Foundation](../roadmap.md#m0)

## Problem statement

Contributors and coding agents need a shared, explicit understanding of the architecture, the decisions behind it and the order of work.

## Objective

Produce architecture documentation, ADRs, a milestone roadmap, detailed task files and a machine-readable task index.

## Detailed implementation requirements

1. ADR-0001…0016 covering platform, boundaries, configuration, policy, providers, CLI, telemetry, lifecycle, budget, merging, GitHub, persistence, review, testing.
2. Architecture, security, integration, product, development, operations and governance documents.
3. Roadmap with objective, scope, deliverables, prerequisites, dependencies, risks, acceptance criteria, DoD, complexity and verification per milestone; critical path.
4. One Markdown file per task with standard front matter and sections; `docs/roadmap/tasks.json`.

## Relevant components

`docs/**`, `IMPLEMENTATION_STATUS.md`.

## Proposed approach

Generate repetitive structure (front matter, dependency lists, roadmap tables) from one canonical list so it cannot drift; write content by hand.

## Expected artifacts

- `docs/decisions/*.md`
- `docs/architecture/*.md` and other docs
- `docs/roadmap/roadmap.md`, `docs/roadmap/tasks/*.md`, `docs/roadmap/tasks.json`

## Acceptance criteria

- [x] Every milestone M0–M12 documented with all required fields.
- [x] 114 task files with required front matter and sections.
- [x] Index consistent and dependency graph acyclic (BARC-008 tests).

## Required tests

- `TaskIndexTests` and `DocumentationLinkTests` in `tests/Barc.Repository.Tests`.

## Security considerations

Documentation must never claim unimplemented security controls; each page carries a status line.

## Documentation updates

- This task is documentation.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-001](BARC-001.md) — Repository skeleton, licensing and governance documents
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
