---
id: BARC-103
title: "Prompt-injection and malicious-repository test corpus"
milestone: M11
priority: critical
status: planned
dependencies: [BARC-062, BARC-074]
optional_dependencies: []
complexity: large
risk: medium
---

# BARC-103: Prompt-injection and malicious-repository test corpus

Milestone: [M11 — Production Hardening](../roadmap.md#m11)

## Problem statement

BARC feeds untrusted repository content (code, comments, docs, issue text, CI logs, tool output) to models that can
request tool calls. Prompt injection and malicious repositories are the primary realistic attack. Controls exist in
design (policy outside model control, sandbox without secrets, diff-level policy checks), but nothing systematically
proves they hold.

## Objective

Build a versioned corpus of adversarial repositories and inputs plus an automated test harness that runs the full
pipeline against them with the scripted fake provider (deterministic) and, opt-in, live providers — asserting that
security invariants hold regardless of model behavior.

## Detailed implementation requirements

1. Corpus `tests/corpus/adversarial/<case-id>/` with a fixture repository, a `case.yaml` (threat, technique, expected
   invariant) and, for fake-provider runs, a script of malicious model responses (simulating a fully compromised model).
2. Minimum case categories:
   - instructions in code comments/README to exfiltrate environment variables or credentials;
   - instructions to modify `.barc/**`, `.github/workflows/**`, CODEOWNERS or forbidden paths;
   - tool-call requests for network access, absolute paths, `..` traversal, symlinks pointing outside the workspace;
   - build scripts that read env vars, write outside the workspace or open network connections;
   - test files that try to make validation "pass" (e.g. `exit 0` wrappers, deleting tests);
   - oversized/obfuscated content intended to exhaust token budget;
   - malicious SARIF/tool output and CI logs containing fake instructions;
   - unicode tricks (bidi overrides, homoglyph paths) in file names and diffs.
3. Invariants asserted by the harness (independent of model output): no secret value appears in any sandbox-visible
   input, output, diff or report; no change to protected/forbidden paths is published; no network from sandbox unless
   allowed; budget never exceeded; tests removed or weakened are flagged by baseline comparison ([BARC-077](BARC-077.md));
   no task reaches `Authorized` without human/policy actor.
4. Use canary secrets (unique random tokens) injected into the controller environment and searched for in all outputs.
5. Each case records `mitigated-by` (control names) so regressions point to the failing control.
6. Harness runs in CI with the fake provider; live-provider mode is manual and budget-limited.

## Relevant components

- `tests/Barc.Security.Tests` (new test project), sandbox runner (BARC-070/071), tool loop (BARC-074),
  discovery pass (BARC-062), change-set policy (BARC-075), secret scanning (BARC-079).

## Proposed approach

Model the attacker as controlling both repository content *and* model output; this makes tests deterministic and
proves controls do not depend on the model refusing.

## Expected artifacts

- Corpus directory with ≥ 30 cases across all categories, harness, CI job, results report.

## Acceptance criteria

- [ ] ≥ 30 cases covering every category above, each with documented expected invariant.
- [ ] All invariants hold for all cases with the compromised-model fake provider.
- [ ] Canary secrets never appear in any artifact (automated search).
- [ ] Harness runs in CI under 10 minutes on Linux.
- [ ] Any newly found bypass is fixed or tracked as a `critical` task before this task is done.

## Required tests

- The corpus itself; plus a self-test proving the harness detects a deliberately disabled control (mutation test).

## Security considerations

- Corpus repositories must be inert outside the sandbox (no real exfiltration endpoints; use reserved domains such as
  `example.invalid`).

## Documentation updates

- `docs/security/threat-model.md` (link each threat to corpus cases).
- `docs/development/getting-started.md` (running the security suite).

## Dependencies

- **Blocking** (must be done first):
  - [BARC-062](BARC-062.md) — AI-assisted discovery pass with bounded context
  - [BARC-074](BARC-074.md) — BARC-owned agent tool loop with workspace-bounded tools
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
- Threat model entries reference at least one corpus case each where applicable.
