# Discovery and planning

> **Status:** Implemented in 0.1: the `Finding` record, `FindingCategory`, the `FindingFingerprint` value format and
> discovery-related configuration (`discovery.*`, `risk.*`). Everything else on this page is planned (M3, M6).

Discovery produces **findings** (evidence-backed observations). Planning turns selected findings into **tasks**
with bounded plans. Neither step authorizes anything: authorization is a separate lifecycle transition that only
a human or an explicit policy rule can perform ([task-lifecycle.md](task-lifecycle.md)).

## 1. Pipeline

```mermaid
flowchart LR
  subgraph Discover
    A1[Deterministic analyzers<br/>BARC-034..038] --> N
    A2[SARIF import<br/>BARC-039] --> N
    A3[AI discovery pass<br/>BARC-062] --> N
    N[Intake: normalize,<br/>verify evidence,<br/>fingerprint, dedup<br/>BARC-060]
  end
  N --> SUP{Suppressed?<br/>BARC-061}
  SUP -- yes --> DROP[(recorded, not proposed)]
  SUP -- no --> EV[Evaluate<br/>BARC-063]
  EV --> RISK[Risk classifier<br/>BARC-064]
  RISK --> PRI[Prioritize under budget<br/>BARC-065]
  PRI --> PLAN[Plan<br/>BARC-066]
  PLAN --> AUTH{Authorize<br/>BARC-067}
  AUTH -- policy or human --> EXEC[Execution]
  AUTH -- not authorized --> WAIT[(awaiting human)]
```

## 2. The finding contract

| Field | Purpose | Notes |
|---|---|---|
| `Id` | Identity of this observation | Time-ordered GUID |
| `Fingerprint` | Identity across runs | `fp<version>:<sha256 hex>`; see §3 |
| `Category` | Extensible kebab-case category | Well-known: technical-debt, duplication, testing, correctness, performance, architecture, maintainability, documentation, security, obsolescence, simplification, dependencies |
| `Title`, `Description` | Human explanation | Untrusted if model-produced; rendered as text, never as markup that executes |
| `Evidence` | Why we believe it | Kinds: tool output, code excerpt, measurement, model assessment. Model assessment alone caps confidence at `medium` |
| `AffectedLocations` | Files, symbols, line ranges at the observed commit | Paths verified to exist at intake |
| `ExpectedBenefit` | What improves if addressed | Must be concrete ("removes 3 duplicate parsers") |
| `EstimatedComplexity` | trivial / small / medium / large | `large` findings must be decomposed before planning |
| `Confidence` | low / medium / high | Coarse on purpose; model probabilities are not calibrated |
| `Risk` | low / medium / high / critical | Final value from the rule-based classifier (§5) |
| `SuggestedValidation` | How a fix would be proven | Feeds the plan's validation strategy |
| `Dependencies` | Fingerprints to address first | |
| `CompatibilityImplications` | Public API, behavior or format changes | Raises risk when present |
| `Producer`, `ObservedAtCommit` | Provenance | Required for audit and staleness |

Cost estimates are attached during evaluation, not by producers, because only the evaluator knows the price table
and model selection.

## 3. Fingerprints and deduplication

A fingerprint must be **stable** when unrelated code moves and **different** when the problem differs.
Fingerprint v1 ([BARC-020](../roadmap/tasks/BARC-020.md)) is SHA-256 over a canonical JSON encoding of:

1. algorithm version (`1`);
2. producer identity (analyzer id and rule id, or `ai-discovery` plus the normalized category);
3. category;
4. normalized primary location: repository-relative path (forward slashes, case preserved) plus symbol when
   available — **not** line numbers, which shift with unrelated edits;
5. normalized evidence key chosen by the producer, e.g. a hash of the whitespace-normalized code tokens involved.

Rules:

- Two findings with the same fingerprint are the same finding; intake keeps the earliest and appends observations.
- Renames are handled by producers that emit symbol-based keys; path-only keys deliberately treat a moved file as
  a new location, after which the old fingerprint becomes stale and is closed as `Superseded`.
- AI-produced findings get fingerprints from the *verified* location and evidence, never from model-generated
  text, so rewording does not create "new" findings.
- The version prefix allows a new algorithm without colliding with stored fingerprints; migrations map old to new.

## 4. Evidence verification (AI findings)

Model output is untrusted. Intake ([BARC-060](../roadmap/tasks/BARC-060.md)) drops or downgrades findings whose
cited files, symbols or line ranges do not exist at the observed commit, whose quoted excerpts do not match the
file content, or whose category is not enabled. Only verified evidence counts toward confidence.

## 5. Evaluation, risk and prioritization

**Evaluation** ([BARC-063](../roadmap/tasks/BARC-063.md)) assigns benefit (ordinal 1–5 with a written rationale),
urgency (security and CI failures are urgent; style is not), and an **estimated cost** from complexity, expected
context size and the price table.

**Risk** ([BARC-064](../roadmap/tasks/BARC-064.md)) is computed by rules: base risk per category, raised by
`risk.rules` path matches, compatibility implications, public API surface, security-sensitive paths, change size
and weak validation coverage. An AI assessment may **raise** risk; it can never lower it below the rule result.

**Prioritization** ([BARC-065](../roadmap/tasks/BARC-065.md)) is deterministic:

1. *Gates* (any failure excludes the finding): confidence ≥ `discovery.min_confidence`; not suppressed; risk
   within what can be authorized or queued for humans; estimated cost fits the remaining task budget; open
   proposals < `pull_requests.max_open`; no conflicting active task on overlapping files.
2. *Score* = (benefit × confidence weight × urgency) ÷ (estimated cost × risk weight). Weights come from central
   policy; defaults are documented with the implementation.
3. *Tie-break* by ordinal fingerprint order, so identical inputs always produce the same selection.

The selection never changes because budget is "left over" or credits are expiring: the value gates stay fixed
([ADR-0011](../decisions/0011-fail-closed-budget-enforcement.md)).

## 6. Planning

A plan ([BARC-066](../roadmap/tasks/BARC-066.md)) is a structured document: objective, findings addressed, files
expected to change (must be within effective writable paths), approach, explicit non-goals, validation strategy
(required commands plus task-specific checks such as "benchmark X must improve by ≥ 5 % with p < 0.05"),
acceptance criteria, estimated cost and rollback notes. Plans are produced with model assistance but validated
structurally; a plan that names files outside policy is rejected before authorization.

## 7. Avoiding low-value and repetitive work

| Mechanism | Task | Effect |
|---|---|---|
| Rejection memory | [BARC-061](../roadmap/tasks/BARC-061.md) | Rejected fingerprints suppressed for `discovery.rejection_cooldown` (default 90 days) |
| Maintainer suppressions | [BARC-061](../roadmap/tasks/BARC-061.md) | Explicit "won't fix" by fingerprint or pattern, never expiring unless removed |
| Open proposal detection | [BARC-086](../roadmap/tasks/BARC-086.md) | A finding with an open BARC PR is not re-planned |
| Churn guard | [BARC-068](../roadmap/tasks/BARC-068.md) | Files BARC changed recently are not re-touched for the same category within a window |
| Optimization-loop guard | [BARC-068](../roadmap/tasks/BARC-068.md) | A change that reverts or re-shapes a recent BARC change is rejected; performance work requires measured gains |
| Staleness | [BARC-026](../roadmap/tasks/BARC-026.md) | Findings observed at an older commit are re-verified before planning |
| Concurrency | [BARC-092](../roadmap/tasks/BARC-092.md) | Overlapping file sets cannot be executed concurrently |
| Outcome feedback | [BARC-097](../roadmap/tasks/BARC-097.md) | Categories with low acceptance rates get lower weights (operator-visible, never silent) |

## 8. Measuring actual improvement

Each category declares how improvement is measured: duplication (duplicate token count before/after), tests
(covered lines or mutation score where available, never "number of tests"), performance (benchmark distribution
comparison), documentation (broken links fixed), dependencies (advisories resolved). Proposals without a measurable
improvement are reported as such and weighted down ([BARC-097](../roadmap/tasks/BARC-097.md)).
