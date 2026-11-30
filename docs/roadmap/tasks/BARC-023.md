---
id: BARC-023
title: "Append-only, hash-chained audit log"
milestone: M2
priority: high
status: planned
dependencies: [BARC-022]
optional_dependencies: []
complexity: medium
risk: medium
---

# BARC-023: Append-only, hash-chained audit log

Milestone: [M2 — Domain Core, Persistence and Audit](../roadmap.md#m2)

## Problem statement

BARC must be accountable: every decision (authorization, rejection, budget reservation, publication) must be
reconstructable after the fact and tampering must be detectable. Mutable tables alone do not provide that.

## Objective

Implement an append-only audit log with hash chaining in the state store.

## Detailed implementation requirements

1. `AuditEvent { Sequence, OccurredAt, Actor, EventType, SubjectId, Payload (canonical JSON), PreviousHash, Hash }`
   with `Hash = SHA-256(canonical(previousHash, sequence, occurredAt, actor, eventType, subjectId, payload))`.
2. Event types (initial): `task.transition`, `task.authorization`, `task.risk-changed`, `finding.recorded`,
   `finding.suppressed`, `budget.reserved`, `budget.committed`, `budget.released`, `policy.loaded`
   (hash of effective policy), `run.started`, `run.finished`.
3. Appending happens in the same transaction as the state change it describes (no state change without event).
4. `VerifyChainAsync()` recomputes hashes and reports the first broken sequence number.
5. Payloads never contain secrets; untrusted text fields are length-bounded (e.g. 4 KiB) and marked
   `"untrusted": true`.
6. Export: `barc state audit export --format jsonl` (read-only) for external archival.

## Relevant components

- `Barc.Core.Audit` (types, hashing), `Barc.Persistence.Sqlite` (table, append, verify), `Barc.Cli` export command.

## Proposed approach

Single-writer append through `IStateTransaction.Audit.Append(...)`; sequence is monotonically assigned inside the
transaction. Hashing logic lives in Core and is reused by the verifier.

## Expected artifacts

- Audit types, migration script, verify method, export command, tests.

## Acceptance criteria

- [ ] Every task transition persisted via the store produces exactly one `task.transition` event in the same
      transaction.
- [ ] Modifying any stored event (payload, actor, order) makes `VerifyChainAsync` report that sequence.
- [ ] Deleting the last event is detectable when the head hash is recorded externally (run report carries the
      head hash; document this limitation).
- [ ] Export output is valid JSON Lines and contains no secret-like values (secret heuristic test).

## Required tests

- Chain construction/verification; tamper tests (update, delete middle, reorder); transaction rollback leaves no
  event; export golden test.

## Security considerations

Hash chaining detects tampering but not truncation without an external anchor; the run report publishes the chain
head so platforms (PR body, check run) act as anchors. Do not treat the audit log as confidential-safe storage.

## Documentation updates

- `docs/architecture/persistence-and-recovery.md` (audit section), `docs/architecture/observability.md`.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-022](BARC-022.md) — State store port and SQLite implementation with schema migrations
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
