---
id: BARC-084
title: "Draft pull request creation and update with structured evidence"
milestone: M8
priority: high
status: planned
dependencies: [BARC-027, BARC-083]
optional_dependencies: []
complexity: medium
risk: medium
---

# BARC-084: Draft pull request creation and update with structured evidence

Milestone: [M8 — GitHub Integration](../roadmap.md#m8)

## Problem statement

Reviewers need to understand quickly what a BARC proposal does, why, how it was validated, what it cost and how
risky it is. A bare commit is not reviewable, and BARC must also keep proposals updated rather than opening
duplicates.

## Objective

Create and update draft pull requests whose body is generated from structured data (finding evidence, plan,
validation results, risk, cost) and that are deduplicated per task.

## Detailed implementation requirements

1. `ProposalPublisher` creates a pull request from the published branch to the default branch via the port, as
   draft when `pull_requests.draft` is true (default) and the platform supports drafts.
2. Body sections (Markdown, generated from the run report model of [BARC-027](BARC-027.md)): summary; why (findings
   with evidence links); what changed (file list with sizes); validation (verdict table, baseline comparison);
   risk (level, rules that applied, authorization record: who/what authorized); cost (estimated vs reported, with
   kinds labelled); limitations; how to give feedback; machine-readable block
   `<!-- barc:metadata {json} -->` with task id, fingerprints, run id, change-set hash.
3. All untrusted text (finding descriptions from AI, command output) is escaped/fenced so it cannot inject
   Markdown links, mentions (`@user`) or HTML; mentions are neutralized.
4. Labels from `pull_requests.labels`; respect `pull_requests.max_open` — refuse to open more proposals and mark
   the task `Blocked` (`max_open_reached`).
5. Deduplication: before opening, look up open proposals carrying the same task id or overlapping fingerprints
   and update instead of creating.
6. Body size bounded (platform limit; verify current GitHub maximum) with truncation that keeps the metadata block.
7. Task transitions to `Review` only after the proposal exists; proposal URL stored on the task attempt.

## Relevant components

- `Barc.Core.Platforms` (`ProposalPublisher`, body renderer), GitHub adapter, run report model.

## Proposed approach

Render the body from a typed `ProposalModel` with a pure renderer and snapshot tests; the renderer is shared with
`barc execute`'s `report.md`.

## Expected artifacts

- `ProposalPublisher`, `ProposalBodyRenderer`, metadata block parser, snapshot fixtures.

## Acceptance criteria

- [ ] Proposals are opened as drafts by default and carry configured labels.
- [ ] A second run for the same task updates the existing proposal instead of opening a new one.
- [ ] `max_open` is enforced across runs.
- [ ] Injection fixtures (`@org/team`, `<img src=…>`, `[click](javascript:…)`) render inert.
- [ ] The metadata block round-trips through the parser.

## Required tests

- Renderer snapshot tests; escaping tests; dedup and `max_open` tests against the in-memory platform; truncation test.

## Security considerations

PR bodies are a channel from untrusted content to humans and to other bots: neutralize mentions, links and HTML
to prevent phishing, notification spam and instruction injection into other automation. Never include secrets
or full command output.

## Documentation updates

- `docs/integrations/github.md` — proposal format.
- `docs/architecture/observability.md` — relationship between run reports and proposal bodies.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-027](BARC-027.md) — Run report model, JSON schema and Markdown rendering
  - [BARC-083](BARC-083.md) — Branch and commit publishing with provenance trailers
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
- A sample rendered proposal body is included in `docs/integrations/github.md`.
