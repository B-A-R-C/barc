---
id: BARC-011
title: "Glob path matcher with specified, tested semantics"
milestone: M1
priority: critical
status: planned
dependencies: [BARC-004]
optional_dependencies: []
complexity: medium
risk: medium
---

# BARC-011: Glob path matcher with specified, tested semantics

Milestone: [M1 — Configuration, Policy and CLI](../roadmap.md#m1)

## Problem statement

Path patterns appear in `repository.include/exclude`, `paths.allowed/forbidden`, `risk.rules[].paths` and, later,
in central policy and change-set enforcement. Today `PathPatterns.Validate` (src/Barc.Configuration/Validation/PathPatterns.cs)
only checks syntax; there is no matcher, so the meaning of a pattern is undefined. A security policy whose patterns
have ambiguous semantics is not a policy.

## Objective

Provide one deterministic, platform-independent glob matcher with fully specified semantics, used by every
component that evaluates repository paths.

## Detailed implementation requirements

1. Matching operates on **normalized repository-relative paths**: forward slashes, no leading `/`, no `.`/`..`
   segments, no trailing slash, NFC-normalized Unicode. A `RepositoryPath` value type performs normalization
   and rejects paths that cannot be normalized (absolute, escaping the root, NUL/control characters).
2. Pattern syntax (v1, frozen once released):
   - `*` matches zero or more characters within one segment (never `/`);
   - `**` as a whole segment matches zero or more segments (`src/**` matches `src` and everything below;
     `**/bin/**` matches `bin` at any depth); `**` adjacent to other characters (`a**b`) is a syntax error;
   - `?` matches exactly one character other than `/`;
   - character classes (`[abc]`, `[a-z]`, `[!x]`) are **not** supported in v1 and are a syntax error, as are
     braces (`{a,b}`) and escapes (`\`), to keep patterns reviewable;
   - a pattern without `/` (e.g. `*.lock`) matches **only at the repository root** (no implicit `**/`);
   - dotfiles are matched by `*` and `**` like any other name (no gitignore-style hiding);
   - a trailing `/` in a pattern is a syntax error (directories are expressed as `dir/**`).
3. Matching is **case-sensitive (ordinal) on all platforms**. Rationale: repository content is case-sensitive
   in git; a case-insensitive match on Windows/macOS would make policy evaluation platform-dependent. Document
   that `Src/**` does not match `src/x`.
4. Patterns compile once into an immutable `PathPattern`; matching must be linear in path length (no regex
   backtracking; implement a segment-based matcher, not a regex translation).
5. `PathPatternSet` evaluates include/exclude semantics: `IsMatch(path)` = any include matches and no exclude
   matches. Forbidden always wins over allowed; protected paths (`PathPatterns.Protected`) always win over both.
6. Extend `PathPatterns.Validate` to use the compiler, so configuration validation rejects unsupported syntax
   with `CFG0106` and a precise message.

## Relevant components

- `Barc.Core` — new namespace `Barc.Core.Paths` (`RepositoryPath`, `PathPattern`, `PathPatternSet`); no packages.
- `Barc.Configuration.Validation.PathPatterns` — delegate syntax validation to `PathPattern.TryCompile`.
- Future consumers: [BARC-014](BARC-014.md), [BARC-031](BARC-031.md), [BARC-073](BARC-073.md), [BARC-075](BARC-075.md).

## Proposed approach

Split pattern and path into segments; match recursively with memoization over (patternIndex, segmentIndex) for
`**`, and a simple two-pointer matcher for `*`/`?` within a segment. Keep `PathPatterns.TargetsProtectedPath`
but reimplement it via matching against the protected set rather than string prefixes.

## Expected artifacts

- `src/Barc.Core/Paths/RepositoryPath.cs`, `PathPattern.cs`, `PathPatternSet.cs`
- Updated `src/Barc.Configuration/Validation/PathPatterns.cs`
- `tests/Barc.Core.Tests/Paths/PathPatternTests.cs` with a table-driven conformance corpus
  (`tests/Barc.Core.Tests/Paths/glob-conformance.txt`: `pattern<TAB>path<TAB>expected`)

## Acceptance criteria

- [ ] Every rule in requirement 2 and 3 is covered by at least two conformance rows (positive and negative).
- [ ] `[a]`, `{a,b}`, `a**b`, `dir/`, `\*` are rejected by `barc config validate` with `CFG0106`.
- [ ] Matching a 4 KiB path against a pathological pattern (`**/**/**/…/*a`) completes in < 10 ms.
- [ ] `RepositoryPath` rejects `../x`, `/etc`, `C:/x`, `a/./b`, `a\b` and paths containing NUL.
- [ ] Protected paths cannot be matched as writable by any combination of allowed/forbidden patterns.
- [ ] No regular expressions are used in the matcher.

## Required tests

- Conformance corpus (≥ 60 rows) run as a theory.
- Case-sensitivity test asserting identical results regardless of `OperatingSystem`.
- Root-only semantics: `*.lock` matches `a.lock` but not `src/a.lock`.
- `**` zero-segment cases: `src/**` matches `src`; `**/x` matches `x`.
- Performance guard test for requirement 4.
- Property-style test: for random generated paths, `PathPatternSet` with protected paths never reports a
  protected path as writable.

## Security considerations

This matcher is a policy enforcement primitive; mismatches are privilege escalations. Avoid regex (ReDoS),
avoid platform APIs (`Path.GetFullPath`, `FileSystemName.MatchesSimpleExpression`) whose semantics differ by OS.
Unicode normalization prevents look-alike bypasses via decomposed characters.

## Documentation updates

- `docs/operations/configuration-reference.md` — "Path patterns" section with the full semantics table.
- `docs/architecture/configuration.md` — precedence of protected > forbidden > allowed.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-004](BARC-004.md) — Repository configuration schema v1, loader and validator
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
- The conformance corpus file is referenced from the configuration reference as the normative examples.
