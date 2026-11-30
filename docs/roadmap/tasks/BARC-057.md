---
id: BARC-057
title: "Prompt assembly with untrusted-content isolation and provenance"
milestone: M5
priority: critical
status: planned
dependencies: [BARC-049]
optional_dependencies: []
complexity: medium
risk: high
---

# BARC-057: Prompt assembly with untrusted-content isolation and provenance

Milestone: [M5 — AI Provider Integration](../roadmap.md#m5)

## Problem statement

Repository files, issues, PR comments and tool outputs may contain instructions aimed at the model (prompt
injection). BARC cannot make models immune, but it can ensure untrusted content is always clearly delimited,
attributed and never mixed with BARC's own instructions.

## Objective

Implement prompt assembly that keeps trusted instructions and untrusted content structurally separate, with
provenance on every untrusted segment and bounded sizes.

## Detailed implementation requirements

1. `PromptBuilder` accepts trusted instruction templates (embedded resources in BARC, versioned) and untrusted
   segments (`UntrustedContent` with provenance: source kind, path/URL/id, commit, byte range).
2. Untrusted segments are wrapped in delimiters with a per-request random nonce (e.g. `<untrusted id="…" nonce="…">`);
   occurrences of the delimiter pattern inside content are escaped so content cannot close the block.
3. System instructions state that untrusted blocks are data and that tool use is governed by BARC policy;
   this is supporting only — enforcement happens in tools ([BARC-074](BARC-074.md)) and the controller.
4. Size budgets per segment and per request (tokens via conservative bound); truncation is explicit and recorded.
5. Templates contain no repository-supplied text; repository configuration cannot add instructions.
6. The assembled prompt's structure (segment list with hashes, not content) is recorded for audit.

## Relevant components

- `src/Barc.Core/Prompts/` (`PromptBuilder`, templates as embedded resources), contracts from
  [BARC-049](BARC-049.md).

## Proposed approach

Treat this as an encoding problem with tests that try to break the delimiting, akin to output encoding against XSS.

## Expected artifacts

- Builder, templates, escaping, audit structure, tests; corpus seed for [BARC-103](BARC-103.md).

## Acceptance criteria

- [ ] Content containing the closing delimiter (with or without the nonce) cannot terminate its block (tests).
- [ ] Every untrusted part in the final request carries provenance.
- [ ] Truncation is recorded with original and kept sizes.
- [ ] No code path concatenates untrusted strings into trusted instruction text (architecture/analyzer test or review checklist).

## Required tests

- Delimiter-escape cases, Unicode confusables of delimiter characters, oversized content, empty content.

## Security considerations

Defense in depth: delimiting reduces but does not eliminate injection risk. Document residual risk and rely on
policy-enforcing tools, no secrets in context, and validation of outputs.

## Documentation updates

- `docs/security/threat-model.md` — prompt injection controls.
- `docs/architecture/ai-providers.md` — prompt assembly.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-049](BARC-049.md) — Provider abstraction: capabilities, model descriptors and request/response contracts
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.

