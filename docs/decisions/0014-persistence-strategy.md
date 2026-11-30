# ADR-0014: Persistence: embedded SQLite state store, reconcilable from the platform

- Status: Proposed — the hosted-CI storage location needs maintainer confirmation (see Open question)
- Date: 2026-11-30

## Context

Findings, tasks, transitions, budget ledger entries, run journals and suppression memory must survive between
runs. BARC runs in ephemeral CI jobs and on developer machines; operating a database server is not acceptable for
the initial audience.

## Decision

1. Define a **state store port** in `Barc.Core` and implement it with **embedded SQLite** (BARC-022) using
   explicit, versioned schema migrations and transactions. Budget reservations and step journals require
   transactional guarantees, which rules out ad-hoc JSON files.
2. **Reconcilability principle:** everything externally visible carries enough metadata to rebuild essential
   state if the store is lost: pull requests and commits carry finding fingerprints and task ids in trailers;
   rejection is observable from closed proposals. Loss of the store must never cause unauthorized work — at worst
   duplicate *findings*, which deduplication then suppresses.
3. Budget ledger loss is handled fail-closed: without a ledger for the current period BARC assumes the period's
   budget is exhausted until an operator restores or explicitly resets it.

## Open question (requires maintainer decision)

Where does the SQLite file live for GitHub Actions runs? Options:

| Option | Pros | Cons |
|---|---|---|
| A. Actions cache / artifacts | No extra infrastructure | Caches are evictable and branch-scoped; artifacts expire; concurrent runs race |
| B. Dedicated orphan branch (`barc-state`) holding an exported snapshot | Versioned, auditable, no infra | Writable by repository writers; needs integrity checks; merge conflicts under concurrency |
| C. Operator-provided storage (object storage, self-hosted runner volume) | Durable, access-controlled | Requires infrastructure and credentials |

Recommendation: **C** for production, **A** as a documented best-effort default for evaluation, with ledger
loss handled fail-closed. This must be confirmed before BARC-087.

## Consequences

- Zero-infrastructure local use; a single file to back up.
- One writer per store; concurrency across machines requires locks (BARC-092).

## Alternatives considered

- **PostgreSQL:** robust, but an operational burden for individual maintainers; can be added behind the port later.
- **Platform as the only store (labels/issues):** rate-limited, not transactional, publicly visible.
