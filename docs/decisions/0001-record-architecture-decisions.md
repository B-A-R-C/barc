# ADR-0001: Record architecture decisions

- Status: Accepted
- Date: 2026-11-30

## Context

BARC is intended to be a long-lived open-source project that makes security-relevant decisions on behalf of
its users. Contributors (human and AI) need to understand *why* the system is shaped the way it is before
changing it, and reviewers need a stable reference to judge whether a change violates an earlier decision.

## Decision

Record every significant architectural decision as a Markdown ADR in `docs/decisions/`, numbered sequentially.
A decision is significant if it constrains more than one component, affects security or compatibility, adds a
runtime dependency, or would be expensive to reverse.

- ADRs are immutable once accepted. Changing a decision means writing a new ADR that supersedes the old one.
- Pull requests that contradict an accepted ADR must either be rejected or include a superseding ADR.
- `docs/decisions/` is a forbidden path in BARC's own configuration: BARC may never rewrite its own decisions.

## Consequences

- Rationale survives contributor turnover and is reviewable in the same workflow as code.
- Slight overhead for significant changes; trivial changes need no ADR.

## Alternatives considered

- **Wiki or issue discussions:** not versioned with the code, hard to review, easily lost.
- **Design comments in code only:** cannot capture cross-cutting decisions or rejected alternatives.
