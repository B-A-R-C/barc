-- BARC state store schema, migration 0002: append-only budget ledger (BARC-043). Never edit after release.

CREATE TABLE ledger_entries (
    seq              INTEGER NOT NULL PRIMARY KEY,
    kind             TEXT    NOT NULL,
    reservation_id   TEXT,
    amount           TEXT,                       -- decimal, invariant culture; signed only for adjustments
    currency         TEXT,
    cost_kind        TEXT,
    expires_at       TEXT,
    overrun          INTEGER NOT NULL DEFAULT 0 CHECK (overrun IN (0, 1)),
    run_id           TEXT,
    task_id          TEXT,
    at               TEXT    NOT NULL,
    idempotency_key  TEXT    NOT NULL,
    actor_kind       TEXT,
    actor_id         TEXT,
    reason           TEXT
) STRICT;

CREATE INDEX ledger_entries_by_reservation ON ledger_entries (reservation_id, seq);
CREATE INDEX ledger_entries_by_kind ON ledger_entries (kind);

CREATE TABLE ledger_entry_scopes (
    seq       INTEGER NOT NULL REFERENCES ledger_entries (seq),
    scope     TEXT    NOT NULL,
    position  INTEGER NOT NULL,
    PRIMARY KEY (seq, scope)
) STRICT;

CREATE INDEX ledger_entry_scopes_by_scope ON ledger_entry_scopes (scope, seq);

-- Idempotency: the stored outcome of every completed ledger operation.
CREATE TABLE ledger_operations (
    idempotency_key  TEXT NOT NULL PRIMARY KEY,
    request_hash     TEXT NOT NULL,
    outcome          TEXT NOT NULL
) STRICT;

CREATE TRIGGER ledger_entries_append_only_update BEFORE UPDATE ON ledger_entries
BEGIN SELECT RAISE(ABORT, 'ledger entries are append-only'); END;
CREATE TRIGGER ledger_entries_append_only_delete BEFORE DELETE ON ledger_entries
BEGIN SELECT RAISE(ABORT, 'ledger entries are append-only'); END;
CREATE TRIGGER ledger_entry_scopes_append_only_update BEFORE UPDATE ON ledger_entry_scopes
BEGIN SELECT RAISE(ABORT, 'ledger entries are append-only'); END;
CREATE TRIGGER ledger_entry_scopes_append_only_delete BEFORE DELETE ON ledger_entry_scopes
BEGIN SELECT RAISE(ABORT, 'ledger entries are append-only'); END;
CREATE TRIGGER ledger_operations_append_only_update BEFORE UPDATE ON ledger_operations
BEGIN SELECT RAISE(ABORT, 'ledger operations are append-only'); END;
CREATE TRIGGER ledger_operations_append_only_delete BEFORE DELETE ON ledger_operations
BEGIN SELECT RAISE(ABORT, 'ledger operations are append-only'); END;
