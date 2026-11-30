---
id: BARC-010
title: "Adopt a code of conduct and designate an enforcement contact"
milestone: M0
priority: medium
status: planned
dependencies: [BARC-001]
optional_dependencies: []
complexity: small
risk: low
---

# BARC-010: Adopt a code of conduct and designate an enforcement contact

Milestone: [M0 — Project Foundation](../roadmap.md#m0)

## Problem statement

A code of conduct requires a real, monitored enforcement contact; adopting one without a contact would be an empty promise.

## Objective

Adopt a code of conduct with a designated enforcement contact.

## Detailed implementation requirements

1. Maintainers choose a code of conduct (recommendation: Contributor Covenant 2.1).
2. Designate an enforcement contact address or process owned by the project, not an individual's private address.
3. Add `CODE_OF_CONDUCT.md` and reference it from `CONTRIBUTING.md` and `README.md`.

## Relevant components

Repository root.

## Proposed approach

Human decision; recorded in `IMPLEMENTATION_STATUS.md` under unresolved decisions until done.

## Expected artifacts

- `CODE_OF_CONDUCT.md`

## Acceptance criteria

- [ ] `CODE_OF_CONDUCT.md` exists with a working enforcement contact.
- [ ] Linked from README and CONTRIBUTING.

## Required tests

- Documentation link test covers the new links.

## Security considerations

The enforcement contact must not expose personal data unnecessarily.

## Documentation updates

- `CONTRIBUTING.md`, `README.md`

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
