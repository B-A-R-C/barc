---
id: BARC-027
title: "Run report model, JSON schema and Markdown rendering"
milestone: M2
priority: high
status: planned
dependencies: [BARC-021]
optional_dependencies: []
complexity: medium
risk: low
---

# BARC-027: Run report model, JSON schema and Markdown rendering

Milestone: [M2 — Domain Core, Persistence and Audit](../roadmap.md#m2)

## Problem statement

Every BARC run must produce a report that humans can read and machines can process: what was analyzed, what was
found, what it cost (and which kind of cost), what was validated, what was proposed and why. There is no report
model yet.

## Objective

Define the versioned run report model, its JSON Schema and a Markdown renderer suitable for GitHub step summaries
and PR bodies.

## Detailed implementation requirements

1. `RunReport` (schema_version 1): run identity and trigger; snapshot; effective policy hash; findings summary
   (counts by category/confidence, new vs duplicate vs suppressed); tasks with state transitions in this run;
   usage and cost **per `CostKind`** (never summing estimated and reported into one figure); validation results;
   proposals (links); failures with stable error codes; audit chain head hash; BARC version; timing.
2. JSON Schema `schemas/barc-run-report.v1.schema.json`; serialization via source-generated
   `System.Text.Json` (snake_case), deterministic ordering.
3. Markdown renderer: concise summary first, then details in collapsible `<details>` blocks; escapes all untrusted
   text (titles, descriptions) to prevent Markdown/HTML injection (no raw HTML from untrusted input, neutralize
   `@mentions` and links to non-allowlisted hosts).
4. Report must state explicitly when capabilities were not executed (e.g. "execution disabled by policy").
5. Size limits: Markdown ≤ 60,000 characters (GitHub summary/PR body limits — verify current limits at
   implementation time); truncate with a pointer to the JSON artifact.

## Relevant components

- `Barc.Core.Reporting` (model), `Barc.Cli` or `Barc.Core.Reporting.Markdown` (renderer), `schemas/`.

## Proposed approach

Model first, golden-file tests for JSON and Markdown from a hand-built sample report.

## Expected artifacts

- Model, schema, renderer, golden files, tests.

## Acceptance criteria

- [ ] Sample report serializes to JSON that validates against the schema.
- [ ] Estimated, reported and billed costs are separate fields and labeled in Markdown.
- [ ] Untrusted strings containing `<script>`, `@org/team`, `[x](javascript:...)` render inert.
- [ ] Oversized reports truncate deterministically with a notice.

## Required tests

- Golden JSON/Markdown tests; schema validation test; injection escaping tests; truncation test.

## Security considerations

Reports are published to PRs and summaries visible to many people: never include secrets, environment dumps or
raw provider responses. Escaping prevents BARC from being used to inject content or ping users.

## Documentation updates

- `docs/architecture/observability.md` — report structure; `docs/operations/logging-and-diagnostics.md`.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-021](BARC-021.md) — Task aggregate completion: plans, attempts, authorization records and risk changes
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
