# ADR-0012: No automatic merging

- Status: Accepted
- Date: 2026-11-30

## Context

The value of BARC depends on trust. An autonomous system that merges its own changes removes the last human
control point, and AI review by the same system is not independent review.

## Decision

BARC never merges changes. It publishes validated changes as (by default draft) pull requests; acceptance is a
human action on the hosting platform, observed by BARC through reconciliation (BARC-086). The configuration
schema contains no auto-merge setting. Revisiting this requires a new ADR with a threat analysis, independent
review requirements (ADR-0015) and evidence from production use.

## Consequences

- Throughput is bounded by human review capacity; BARC therefore limits open proposals (`pull_requests.max_open`)
  and must make proposals easy to review.

## Alternatives considered

- **Auto-merge for low-risk changes:** attractive for dependency bumps, but deferred until BARC has a track record
  and independent review integrations.
