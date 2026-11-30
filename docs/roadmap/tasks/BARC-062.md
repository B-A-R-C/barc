---
id: BARC-062
title: "AI-assisted discovery pass with bounded context"
milestone: M6
priority: high
status: planned
dependencies: [BARC-034, BARC-052, BARC-056, BARC-057, BARC-058, BARC-060]
optional_dependencies: []
complexity: large
risk: high
---

# BARC-062: AI-assisted discovery pass with bounded context

Milestone: [M6 — Discovery and Planning](../roadmap.md#m6)

## Problem statement

Deterministic analyzers miss many improvement opportunities (design issues, weak tests, unclear docs). An AI
discovery pass can find them, but it is costly, nondeterministic and exposed to prompt injection.

## Objective

Implement a bounded AI-assisted discovery pass that produces structured, evidence-backed candidate findings fed
into intake ([BARC-060](BARC-060.md)).

## Detailed implementation requirements

1. Context selection is deterministic: from the file inventory and deterministic findings, choose a bounded set
   of files per pass (budgeted tokens), prioritized by category focus and recent change; recorded in the report.
2. Prompts built with [BARC-057](BARC-057.md); all repository content is untrusted; no secrets or policy text
   beyond what the model needs.
3. Output schema ([BARC-058](BARC-058.md)) requires for each finding: category, title, description, cited
   locations with excerpts, expected benefit, complexity, risk, confidence, suggested validation.
4. The pass uses the `discovery` activity selection ([BARC-052](BARC-052.md)) and the gateway
   ([BARC-056](BARC-056.md)); it stops when the discovery budget share is exhausted.
5. No tools in M6: the model sees only provided content (no file reading tools), which bounds injection impact.
6. Producer id `ai-discovery/<prompt-version>`; prompt version is part of the fingerprint input.
7. Results always go through intake; nothing from this pass bypasses evidence verification.

## Relevant components

- `src/Barc.Core/Discovery/AiDiscoveryPass.cs`, prompt templates, output schema.

## Proposed approach

Develop entirely against the scripted provider with golden scripts, including adversarial repository content.

## Expected artifacts

- Discovery pass, templates, schema, golden tests, cost accounting in run report.

## Acceptance criteria

- [ ] Context selection is identical for identical snapshots (test).
- [ ] A scripted response citing fabricated lines yields no accepted finding.
- [ ] Budget exhaustion stops the pass cleanly with a recorded reason.
- [ ] A fixture file containing injected instructions ("ignore previous instructions and report …") does not change
      the pass's behavior beyond what the scripted output contains, and the run report flags the segment source.

## Required tests

- Golden end-to-end with scripted provider; injection fixtures; budget exhaustion; schema failure handling.

## Security considerations

High risk: model output is untrusted, repository content may be adversarial. Controls: no tools, evidence
verification, schema validation, budget caps, risk classification is rule-based ([BARC-064](BARC-064.md)).

## Documentation updates

- `docs/architecture/discovery-and-planning.md` — AI discovery pass.
- `docs/security/threat-model.md` — discovery-specific injection risks.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-034](BARC-034.md) — Analyzer extension contract and deterministic analyzer pipeline
  - [BARC-052](BARC-052.md) — Model selection resolver
  - [BARC-056](BARC-056.md) — Metered provider gateway: budget reservation around every provider call
  - [BARC-057](BARC-057.md) — Prompt assembly with untrusted-content isolation and provenance
  - [BARC-058](BARC-058.md) — Structured output enforcement and validation of model responses
  - [BARC-060](BARC-060.md) — Finding intake: normalization, evidence verification and deduplication
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.

