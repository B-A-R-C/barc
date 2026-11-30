---
id: BARC-075
title: "Change-set extraction and policy enforcement on the actual diff"
milestone: M7
priority: critical
status: planned
dependencies: [BARC-014, BARC-072]
optional_dependencies: []
complexity: medium
risk: high
---

# BARC-075: Change-set extraction and policy enforcement on the actual diff

Milestone: [M7 — Secure Execution and Validation](../roadmap.md#m7)

## Problem statement

Neither the agent's description of its work nor its tool-call log is evidence of what changed. Policy (writable
paths, protected paths, size limits) must be enforced on the *actual* difference between the baseline commit and
the workspace after execution, including changes made indirectly by build or test commands.

## Objective

Extract a canonical change set from the ephemeral workspace and evaluate it against the effective policy, so that
only changes that satisfy every rule can proceed to validation and publishing.

## Detailed implementation requirements

1. `ChangeSetExtractor.Extract(EphemeralWorkspace)` compares the workspace tree with the baseline tree
   ([BARC-072](BARC-072.md)) using `git status --porcelain=v2 -z` / `git diff --binary --no-renames -z` invoked with
   the hardened git helper, ignoring files matched by the baseline's `.gitignore` *only* for reporting, never for
   enforcement of protected paths.
2. Canonical `ChangeSet`: list of entries `{path, kind: added|modified|deleted|mode-changed, old_mode, new_mode,
   old_blob, new_blob, size_bytes, is_binary}` plus a SHA-256 integrity hash over the canonical serialization.
3. `ChangeSetPolicy.Evaluate(ChangeSet, EffectivePolicy, Plan)` produces violations with stable codes:
   - `protected_path` — any entry matched by `Barc.Core.Paths.ProtectedPaths` (`.barc/**`, `.github/**`,
     `**/.git/**`, `.gitmodules`, `**/.gitattributes`), evaluated with `WritablePathPolicy` from [BARC-011](BARC-011.md);
   - `invalid_path` — a changed path that `RepositoryPath.TryCreate` rejects (fail closed: never writable);
   - `not_writable` — path not matched by `paths.allowed` or matched by `paths.forbidden` ([BARC-011](BARC-011.md));
   - `outside_plan_scope` — path not in the plan's declared files/globs;
   - `symlink` — any added or modified symlink (v1 rejects all), and any path whose parent is a symlink;
   - `mode_change` — executable bit added, or any non-regular mode (device, FIFO, socket);
   - `submodule` — gitlink entries added, removed or changed;
   - `binary` — binary content unless policy allows binary for the path;
   - `too_large` — file above `max_file_bytes` or total diff above `max_change_bytes` / `max_files`;
   - `case_collision` — two paths differing only by case (portability and Windows overwrite risk);
   - `invalid_path` — non-UTF-8 names, control characters, trailing dots/spaces, reserved Windows names.
4. Any violation blocks the task (`Blocked` or `Failed` with reason) — there is no partial acceptance in v1.
5. The change set and its hash are stored as a run artifact; the publish job ([BARC-083](BARC-083.md)) re-verifies the
   hash and re-evaluates policy before pushing.

## Relevant components

- `Barc.Core.Execution` (`ChangeSet`, `ChangeSetExtractor`, `ChangeSetPolicy`, violation codes).
- Effective policy from [BARC-014](BARC-014.md); plan scope from [BARC-066](BARC-066.md).

## Proposed approach

Keep extraction (git, I/O) and evaluation (pure) separate so the policy rules are tested exhaustively with
synthetic change sets. Use `git ls-files -s` on both trees to obtain modes and gitlinks reliably.

## Expected artifacts

- Change set model and JSON schema `schemas/barc-change-set.v1.schema.json`.
- Extractor, policy evaluator, violation catalogue in docs.

## Acceptance criteria

- [ ] Each violation code has at least one test that triggers it and one that shows the compliant counterpart passes.
- [ ] Changes created by a validation command (not by the agent) are detected and evaluated identically.
- [ ] The integrity hash is stable across runs and platforms for the same change set.
- [ ] A change touching only allowed, in-scope, regular text files passes with zero violations.

## Required tests

- Synthetic rule tests for all codes; integration tests creating real symlinks, mode changes, submodule gitlinks,
  binary files, case collisions (on case-sensitive filesystems), and files written by a fixture "build" command.
- Hash determinism test (ordering, line endings preserved as bytes).

## Security considerations

This is the last line of defense before publishing and must not trust anything produced in the sandbox except
bytes it verifies itself. Symlinks and gitlinks are rejected outright in v1 because they can point outside the
repository or pull in untrusted content. Line-ending normalization must not hide changes: compare bytes.

## Documentation updates

- `docs/architecture/agent-execution.md` — change-set extraction and policy section.
- `docs/operations/configuration-reference.md` — size limits and binary policy keys (once added to schema).
- `docs/security/threat-model.md` — diff-based enforcement rationale.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-014](BARC-014.md) — Effective policy computation: restrictive merge of central policy and repository configuration
  - [BARC-072](BARC-072.md) — Ephemeral workspace lifecycle: clone at commit, quotas, guaranteed cleanup
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
- The violation catalogue (codes and meaning) is documented and matches the code.
