---
id: BARC-079
title: "Secret and sensitive-content scanning of change sets and outputs"
milestone: M7
priority: critical
status: planned
dependencies: [BARC-075]
optional_dependencies: []
complexity: medium
risk: high
---

# BARC-079: Secret and sensitive-content scanning of change sets and outputs

Milestone: [M7 — Secure Execution and Validation](../roadmap.md#m7)

## Problem statement

Changes produced by an agent, and outputs of commands run in the sandbox, may contain secrets: tokens read from
test fixtures, credentials an agent hallucinated into config files, or exfiltration attempts encoding data into a
change. Anything leaving the sandbox (change sets, logs, reports, PR bodies) must be scanned before publication.

## Objective

Scan change sets, validation output excerpts, transcripts and reports for secrets and sensitive content, and block
or redact before anything is stored as an artifact or published.

## Detailed implementation requirements

1. `SecretScanner` with pluggable detectors: (a) known token formats (reuse and extend the configuration
   `SecretPatterns`: Anthropic, OpenAI, GitHub, AWS, Google, Slack, private keys, JWTs), (b) high-entropy strings in
   assignment contexts (`key = "…"`) with conservative thresholds, (c) exact-match detection of the controller's own
   configured secret values (hashed comparison, values never logged).
2. Change sets: any *added or modified line* matching a detector blocks the task with `secret_detected`, listing
   path and line, never the value. Pre-existing matches in unchanged lines are ignored.
3. Outputs and reports: matches are replaced by `[REDACTED:<detector>]` before persistence or publication.
4. Exact-match detection of controller secrets in *any* sandbox output is a security event: abort the run, mark
   the task `Blocked`, emit an audit event ([BARC-023](BARC-023.md)) and an error-level log.
5. Detectors use regexes with timeouts and size limits; scanning is linear in input size.
6. Allowlist: a repository may mark test fixtures as known fake secrets only via central policy (not repository
   configuration), keyed by path and SHA-256 of the line.

## Relevant components

- `Barc.Core.Security` (new namespace): scanner, detectors, redactor.
- Change set (BARC-075), validation results (BARC-076), transcripts (BARC-074), run reports (BARC-027).

## Proposed approach

Share the pattern catalogue with `Barc.Configuration.Yaml.SecretPatterns` by moving it to `Barc.Core.Security`;
keep detectors data-driven and covered by a corpus of positive and negative samples.

## Expected artifacts

- Scanner, detectors, redactor, test corpus `tests/Fixtures/secrets/`.

## Acceptance criteria

- [ ] An added line containing a GitHub token format blocks the task; the report shows path and line only.
- [ ] Controller secret values appearing in sandbox output abort the run and create an audit event (test with a fake secret).
- [ ] Redacted reports contain no detector match (re-scan test).
- [ ] Scanning 50 MB of input completes within the configured time limit without catastrophic regex backtracking.

## Required tests

- Positive/negative corpus per detector; diff-line attribution; redaction idempotence; exact-match with secret
  split across lines and base64-encoded (documented as partially detectable).

## Security considerations

Heuristic scanning has false negatives (encoded or split secrets); the primary control remains that the sandbox
never has secrets. Never include secret values, hashes of short secrets, or partial values in logs. Treat a match of
a controller secret as evidence of a boundary failure.

## Documentation updates

- `docs/security/threat-model.md` — secret exfiltration controls.
- `docs/operations/authentication-and-secrets.md` — how controller secrets are protected and scanned.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-075](BARC-075.md) — Change-set extraction and policy enforcement on the actual diff
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
- The configuration secret patterns and the scanner share one catalogue (no duplicated regexes).
