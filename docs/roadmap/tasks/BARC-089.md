---
id: BARC-089
title: "Optional issue creation for findings that need human decisions"
milestone: M8
priority: low
status: planned
dependencies: [BARC-061, BARC-082]
optional_dependencies: []
complexity: small
risk: low
---

# BARC-089: Optional issue creation for findings that need human decisions

Milestone: [M8 — GitHub Integration](../roadmap.md#m8)

## Problem statement

Some findings should not become code changes: they need a human decision (architecture questions, high-risk
security findings, low-confidence observations). Today such findings would only appear in run reports that few
people read.

## Objective

Optionally create platform issues for selected findings, deduplicated by fingerprint and respecting suppression
memory, so humans can triage them where they already work.

## Detailed implementation requirements

1. Opt-in via configuration (new optional key, e.g. `issues: { enabled: false, categories: [...], min_risk: high,
   max_open: 5, labels: [barc] }`; add to schema v1 as a backward-compatible optional section) and central policy
   permission.
2. Eligible findings: matching categories/risk, not suppressed ([BARC-061](BARC-061.md)), no open BARC issue or
   proposal with the same fingerprint.
3. Issue body generated from finding data with the escaping rules of [BARC-084](BARC-084.md) and a metadata
   block containing the fingerprint; title bounded.
4. `max_open` enforced; closing an issue as "not planned" (or with a configured label) adds the fingerprint to
   suppression memory via reconciliation.
5. Uses an installation token with `issues: write` only ([BARC-082](BARC-082.md)).

## Relevant components

- `Barc.Core.Platforms` (`FindingIssuePublisher`), configuration schema/validator, GitHub adapter.

## Proposed approach

Reuse the proposal renderer components and dedup lookup; keep issue creation a separate, explicitly enabled step
in the run pipeline.

## Expected artifacts

- Publisher, configuration additions (schema, validator, docs), reconciliation hook for closed issues.

## Acceptance criteria

- [ ] Disabled by default; enabling without central policy permission yields a validation error or a no-op with a warning (documented choice).
- [ ] The same fingerprint never produces two open issues.
- [ ] `max_open` is enforced; suppressed fingerprints produce no issues.
- [ ] Issue bodies neutralize mentions and HTML.

## Required tests

- Eligibility rules; dedup; suppression on close; configuration validation and schema conformance tests.

## Security considerations

Issues on public repositories are public: never include secret-scanner matches, private paths outside scope or
exploit details for unpatched vulnerabilities — security findings above a threshold must instead go to the
repository's private vulnerability reporting channel or remain in private reports.

## Documentation updates

- `docs/operations/configuration-reference.md` — `issues` section.
- `docs/integrations/github.md` — issue creation.
- `schemas/barc-config.v1.schema.json` and `examples/` as needed.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-061](BARC-061.md) — Suppression memory: rejected fingerprints, cooldowns and maintainer suppressions
  - [BARC-082](BARC-082.md) — GitHub App authentication with least-privilege installation tokens
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
