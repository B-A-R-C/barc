---
id: BARC-020
title: "Finding fingerprint algorithm v1"
milestone: M2
priority: critical
status: done
dependencies: [BARC-003, BARC-011]
optional_dependencies: []
complexity: medium
risk: medium
---

# BARC-020: Finding fingerprint algorithm v1

Milestone: [M2 — Domain Core, Persistence and Audit](../roadmap.md#m2)

## Problem statement

`FindingFingerprint` (src/Barc.Core/Findings/FindingFingerprint.cs) defines only the `fp<version>:<hex>` format.
Deduplication, suppression of rejected proposals and loop prevention all depend on a stable identity that survives
unrelated edits (line shifts, formatting) yet distinguishes genuinely different findings.

## Objective

Specify and implement fingerprint algorithm v1, deterministic across platforms and runs.

## Detailed implementation requirements

1. `FindingFingerprinter.Compute(FingerprintInput)` → `FindingFingerprint` with prefix `fp1:`.
2. `FingerprintInput` components (all required unless noted):
   - `ProducerId` — analyzer/rule id (e.g. `barc.markers/todo`, `sarif:<tool>/<ruleId>`) or `ai-discovery`;
   - `Category` — `FindingCategory`;
   - `PrimaryLocation` — normalized `RepositoryPath` ([BARC-011](BARC-011.md) type) plus optional `Symbol`;
     **line numbers are never included**;
   - `EvidenceKey` — producer-supplied stable key (e.g. normalized code token hash, dependency id + version range);
     producers must document how they derive it.
3. Canonicalization: UTF-8 JSON with fixed property order, no whitespace, symbol names trimmed; `SHA-256` over
   the bytes; lowercase hex. *Amended during implementation: no NFC normalization (see "Implementation notes").*
4. A `FingerprintInput` for AI-produced findings must use an `EvidenceKey` derived from verified evidence
   (cited code excerpt normalized by whitespace collapse), not from model prose, so rephrasing does not create a
   new identity.
5. Golden vectors: a committed table of inputs → expected fingerprints, asserted on all CI platforms.
6. Versioning rule: any change to inputs or canonicalization requires `fp2` and a documented mapping strategy;
   v1 values must remain computable forever.

## Relevant components

- `Barc.Core.Findings` — `FindingFingerprinter`, `FingerprintInput`.

## Proposed approach

Implement canonical JSON by hand with `Utf8JsonWriter` and explicit ordering (no reflection). Provide helpers
`EvidenceKeys.FromCodeExcerpt(string)` (collapse whitespace, strip trailing spaces, normalize line endings) and
`EvidenceKeys.FromParts(params string[])`.

## Expected artifacts

- `src/Barc.Core/Findings/FindingFingerprinter.cs`, `FingerprintInput.cs`, `EvidenceKeys.cs`
- `tests/Barc.Core.Tests/Findings/FingerprintGoldenVectors.json` and tests
- Spec section in `docs/architecture/discovery-and-planning.md`

## Acceptance criteria

- [x] Golden vectors (≥ 15) pass on Linux, Windows and macOS CI.
- [x] Moving a finding to a different line in the same file/symbol yields the same fingerprint.
- [x] Changing producer, category, path, symbol or evidence key yields a different fingerprint.
- [x] CRLF vs LF and trailing-whitespace differences in code excerpts yield the same evidence key.
- [x] ~~Decomposed vs composed Unicode paths yield the same fingerprint.~~ Amended: they are distinct git paths and yield distinct fingerprints, consistently with BARC-011 (tested).
- [x] Output always parses with `FindingFingerprint.Parse`.

## Required tests

- Golden vector theory; invariance tests for each normalization; sensitivity tests for each component.

## Implementation notes

- **No Unicode normalization (deviation from requirement 3).** Under `InvariantGlobalization` .NET cannot
  normalize (`Normalize` is a no-op), and git treats composed and decomposed names as different paths. v1 hashes
  strings exactly as given, consistently with `RepositoryPath` ([BARC-011](BARC-011.md)).
- **Hand-written canonical encoder.** Minimal escaping (`"`, `\`, U+0000–U+001F) and raw UTF-8 otherwise, instead of
  `Utf8JsonWriter`, whose escaping policy could change with a runtime upgrade and silently alter v1 values.
  Unpaired surrogates are rejected instead of collapsing to U+FFFD.
- **Independent golden vectors.** `FingerprintGoldenVectors.json` (17 fingerprints, 7 excerpt keys, 5 parts keys) was
  produced by a separate Python implementation written from the specification; the C# implementation matched all
  vectors on first run.
- **Whitespace** is the fixed ASCII set (space, tab, CR, LF, FF, VT), not `char.IsWhiteSpace`, so that the
  definition is portable across languages and runtime versions.

## Security considerations

Fingerprints drive suppression: an attacker who can force collisions could suppress real findings. SHA-256 over a
canonical encoding with explicit field separation (JSON) prevents ambiguity attacks such as `a|bc` vs `ab|c`.

## Documentation updates

- `docs/architecture/discovery-and-planning.md` — normative fingerprint v1 specification.
- `docs/development/extension-development.md` — how analyzers choose `EvidenceKey`.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-003](BARC-003.md) — Core domain skeleton: task lifecycle state machine and finding model
  - [BARC-011](BARC-011.md) — Glob path matcher with specified, tested semantics
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
- The specification in `docs/architecture/discovery-and-planning.md` references the golden vector file.
