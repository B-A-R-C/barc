---
id: BARC-110
title: "Operations runbooks and troubleshooting completion"
milestone: M11
priority: medium
status: planned
dependencies: [BARC-090]
optional_dependencies: []
complexity: medium
risk: low
---

# BARC-110: Operations runbooks and troubleshooting completion

Milestone: [M11 — Production Hardening](../roadmap.md#m11)

## Problem statement

Operators need procedures for the situations they will actually face: stuck runs, budget exhaustion, revoked
credentials, lost state stores, misbehaving proposals, provider outages. The documentation so far describes design,
not operations.

## Objective

Write tested runbooks for common and critical operational situations, each with symptoms, diagnosis commands and
recovery steps that use real BARC commands.

## Detailed implementation requirements

1. Runbooks (minimum): resuming an interrupted run; clearing a stale repository lock; budget exhausted unexpectedly;
   suspected budget-exhaustion attack; price table missing/outdated; provider outage and rate limiting; credential
   rotation and revocation (provider keys, GitHub App key); lost or corrupted state store (fail-closed ledger
   behavior and restore); emergency stop (disable BARC for a repository and organization); a harmful proposal was
   merged (revert, suppress fingerprint, audit trail review); event storm / recursion suspicion.
2. Each runbook: symptoms, how to confirm (`barc state`, `barc budget status`, run reports, logs), recovery steps,
   verification, and prevention.
3. Every command shown must exist and be verified against the CLI at writing time (doc test executes `--help` for
   each referenced command).
4. Map log event ids and diagnostic codes to runbooks in `docs/operations/troubleshooting.md`.

## Relevant components

- `docs/operations/*`, CLI commands from earlier milestones.

## Proposed approach

Perform each recovery once on a test repository and record the exact steps; do not write runbooks from design alone.

## Expected artifacts

- Updated `docs/operations/troubleshooting.md`, `docs/operations/logging-and-diagnostics.md`,
  `docs/operations/authentication-and-secrets.md`, `docs/operations/deployment.md`; a doc test.

## Acceptance criteria

- [ ] All listed runbooks exist and were executed at least once on a test repository (recorded in the PR).
- [ ] Doc test verifies every referenced command and option exists.
- [ ] Every error-level log event id and every `CFG` diagnostic code links to a troubleshooting entry.

## Required tests

- Documentation command-existence test; link checker passes.

## Security considerations

- Emergency stop and credential revocation runbooks are reviewed by maintainers with security responsibility.

## Documentation updates

- The files listed under Expected artifacts.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-090](BARC-090.md) — Run orchestrator: end-to-end pipeline with checkpoints and resume
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
