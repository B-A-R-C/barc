-- BARC state store schema, migration 0001. Never edit after release: the migrator verifies a SHA-256 of this file.

CREATE TABLE tasks (
    id            TEXT    NOT NULL PRIMARY KEY,
    title         TEXT    NOT NULL,
    origin        TEXT    NOT NULL,              -- JSON: {"fingerprints":[...]} or {"definition":"id"}
    initial_risk  TEXT    NOT NULL,
    state         TEXT    NOT NULL,              -- denormalized for queries; authoritative state is the event replay
    risk          TEXT    NOT NULL,
    version       INTEGER NOT NULL CHECK (version >= 0)
) STRICT;

-- One row per task event (the task's complete, auditable history). Append-only.
CREATE TABLE task_events (
    task_id      TEXT    NOT NULL REFERENCES tasks (id),
    seq          INTEGER NOT NULL CHECK (seq >= 1),
    kind         TEXT    NOT NULL,
    actor_kind   TEXT    NOT NULL,
    actor_id     TEXT    NOT NULL,
    reason       TEXT    NOT NULL,
    occurred_at  TEXT    NOT NULL,                -- ISO 8601 round-trip format, offset preserved
    state_after  TEXT    NOT NULL,
    payload      TEXT    NOT NULL,                -- JSON, kind-specific
    PRIMARY KEY (task_id, seq)
) STRICT;

CREATE TRIGGER task_events_append_only_update BEFORE UPDATE ON task_events
BEGIN
    SELECT RAISE(ABORT, 'task events are append-only');
END;

CREATE TRIGGER task_events_append_only_delete BEFORE DELETE ON task_events
BEGIN
    SELECT RAISE(ABORT, 'task events are append-only');
END;

CREATE TABLE findings (
    seq                 INTEGER NOT NULL PRIMARY KEY,
    id                  TEXT    NOT NULL UNIQUE,
    fingerprint         TEXT    NOT NULL,
    category            TEXT    NOT NULL,
    producer            TEXT    NOT NULL,
    observed_at_commit  TEXT    NOT NULL,
    payload             TEXT    NOT NULL          -- JSON: the complete finding
) STRICT;

CREATE INDEX findings_by_fingerprint ON findings (fingerprint, seq);

CREATE TABLE key_values (
    namespace  TEXT NOT NULL,
    key        TEXT NOT NULL,
    value      TEXT NOT NULL,
    PRIMARY KEY (namespace, key)
) STRICT;
