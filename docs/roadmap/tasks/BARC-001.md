---
id: BARC-001
title: "Repository skeleton, licensing and governance documents"
milestone: M0
priority: high
status: done
dependencies: []
optional_dependencies: []
complexity: small
risk: low
---

# BARC-001: Repository skeleton, licensing and governance documents

Milestone: [M0 — Project Foundation](../roadmap.md#m0)

## Problem statement

A new open-source project needs an unambiguous license, contribution rules, a security policy and a predictable layout before any code is accepted, otherwise early contributions arrive under unclear terms and with inconsistent structure.

## Objective

Provide the repository skeleton and governance documents a serious long-lived project needs.

## Detailed implementation requirements

1. Keep the existing Apache-2.0 `LICENSE`.
2. Create `README.md`, `CONTRIBUTING.md`, `SECURITY.md`, `CHANGELOG.md` and `IMPLEMENTATION_STATUS.md`.
3. Create the `docs/` tree (product, architecture, decisions, security, integrations, development, operations, reference, governance, roadmap), `schemas/`, `examples/`, `src/`, `tests/`.
4. Add `.gitignore`, `.gitattributes` (LF line endings) and `.editorconfig`.

## Relevant components

Repository root; `docs/`.

## Proposed approach

Write documents directly; avoid empty placeholder files — every created file has real content.

## Expected artifacts

- Root governance files
- `docs/` tree
- `.gitignore`, `.gitattributes`, `.editorconfig`

## Acceptance criteria

- [x] All listed files exist with substantive content.
- [x] No empty placeholder files.
- [x] License is Apache-2.0 and referenced by `Directory.Build.props` (`PackageLicenseExpression`).

## Required tests

- Repository consistency tests verify documentation links resolve (BARC-008).

## Security considerations

`SECURITY.md` must describe how to report vulnerabilities privately; enabling GitHub private vulnerability reporting is BARC-009.

## Documentation updates

- This task created the documentation tree.

## Dependencies

- **Blocking** (must be done first):
  - None.
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
- Verified by inspection and by the documentation link test in `tests/Barc.Repository.Tests`.
