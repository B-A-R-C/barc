# Validation architecture

> **Status:** Implemented in 0.1: the `commands` and `validation` configuration sections are validated —
> commands are argument vectors (never shell strings) with timeouts and an explicit `network` request,
> `validation.required` / `optional` must reference defined commands, and enabling `execution` requires at least
> one required validation command. · Planned: the validation pipeline itself
> ([BARC-073](../roadmap/tasks/BARC-073.md), [BARC-075](../roadmap/tasks/BARC-075.md) …
> [BARC-079](../roadmap/tasks/BARC-079.md)). BARC 0.1 executes nothing.

## Principle: an agent's claim is not evidence

A change is proposed only if deterministic checks, run by BARC in the sandbox on the exact change set, produced
passing, machine-readable results. Statements by a model ("tests pass", "this is faster") are recorded as
`ModelAssessment` evidence at most and never satisfy a validation requirement.

Failed, skipped, timed-out or inconclusive validation **never** yields a successful task outcome: the task moves
to `Failed` (or `Blocked`), and the report says why.

## Pipeline

```mermaid
flowchart TD
  CS[Change set from agent workspace] --> POL[Policy check on actual diff<br/>paths, size, binaries, protected files — BARC-075]
  POL -- violation --> F[Failed: policy]
  POL --> SEC[Secret / sensitive content scan — BARC-079]
  SEC -- finding --> F2[Failed: secret]
  SEC --> BASE[Baseline results at base commit<br/>cached per commit — BARC-077]
  BASE --> REQ[Required steps in order, sandboxed — BARC-076]
  REQ -- any non-pass --> F3[Failed: validation]
  REQ --> CMP[Baseline comparison<br/>tests, counts, coverage signals]
  CMP -- regression --> F4[Failed: regression]
  CMP --> OPT[Optional steps<br/>reported, non-blocking]
  OPT --> PERF{Task claims a<br/>performance gain?}
  PERF -- yes --> BM[Benchmark protocol — BARC-078]
  BM -- not significant --> F5[Failed: claim unsupported]
  PERF -- no --> OK[Validated → Review]
  BM --> OK
```

Policy and secret checks run first because they are cheap and must not be bypassable by a validation step that
modifies the workspace. Validation steps run in a fresh copy of the change-set workspace; any file modification
made by a validation step (e.g. a formatter rewriting files) is detected and reported, never silently included.

## Step model

Each step comes from a named command in configuration:

| Field | Source | Notes |
|---|---|---|
| `name` | `commands.<name>` | Stable identifier in results |
| `run` | `commands.<name>.run` | argv; executed without a shell ([BARC-073](../roadmap/tasks/BARC-073.md)) |
| `timeout` | `commands.<name>.timeout` | Hard wall-clock limit; process tree killed on expiry |
| `working_directory` | `commands.<name>.working_directory` | Repository-relative |
| `network` | `commands.<name>.network` | A *request*; granted only if central policy allows it |
| `required` | `validation.required` / `optional` | Required steps gate the outcome |

Task types may add steps (e.g. a performance task adds a benchmark step) but may not remove required ones.

### Step outcomes

| Outcome | Meaning | Gates a required step? |
|---|---|---|
| `passed` | Exit code 0 within limits | passes |
| `failed` | Non-zero exit code | fails |
| `timed-out` | Wall-clock limit reached | fails |
| `error` | Could not start (missing executable, sandbox error) | fails |
| `skipped` | Not run (earlier required failure) | fails if required |
| `modified-workspace` | Step changed tracked files | fails |

## Machine-readable results (planned sketch)

```json
{
  "schema_version": 1,
  "task_id": "task-…",
  "base_commit": "<sha>",
  "change_set_sha256": "<hash of the exact diff validated>",
  "outcome": "failed",
  "steps": [
    {
      "name": "test",
      "required": true,
      "argv": ["dotnet", "test", "--no-build"],
      "outcome": "failed",
      "exit_code": 1,
      "duration_ms": 41230,
      "network_granted": false,
      "output": { "stdout_sha256": "…", "truncated": true, "excerpt": "…" },
      "baseline": { "outcome": "passed" },
      "metrics": { "tests_total": 412, "tests_passed": 411, "tests_failed": 1, "tests_skipped": 0 }
    }
  ],
  "comparison": { "regressions": ["tests_failed increased from 0 to 1"] },
  "claims": [ { "kind": "performance", "status": "not-evaluated" } ]
}
```

The `change_set_sha256` binds results to an exact diff; the publish job re-verifies it
([integrations/github.md](../integrations/github.md)), so a change cannot be altered between validation and
publication.

Output is untrusted: it is size-limited, stored by hash, excerpted for reports and scanned for secrets before it
leaves the sandbox boundary.

## Baseline comparison

[BARC-077](../roadmap/tasks/BARC-077.md). Required steps are also run at the base commit (cached per commit and
configuration hash). A change is rejected if, relative to baseline:

- any required step that passed now fails;
- the number of executed tests decreases, or passed tests decrease, unless the plan explicitly declares test
  removal and lists the removed tests (which raises risk to at least `medium` and requires human review);
- a coverage signal, when the repository provides one, decreases beyond a configured tolerance.

If the baseline itself fails, BARC does not attribute failures to the change: the task becomes `Blocked` with
the reason "baseline failing", except for reactive CI-failure tasks whose purpose is to fix that baseline.

## Protecting test coverage

Test simplification and "redundant test" findings are high-scrutiny by design:

- deleting or skipping tests, weakening assertions, or adding skip attributes is detected in the diff and
  classified as at least `medium` risk;
- the proposal must show which behaviors remain covered (test names or coverage data), otherwise it is not
  proposed;
- disabling, quarantining or skipping tests to make validation pass is a policy violation, never a fix.

## Performance claims

[BARC-078](../roadmap/tasks/BARC-078.md). A task whose stated benefit is performance must include a benchmark
command. BARC runs baseline and change alternately, several repetitions each, on the same runner, and reports
median, dispersion and the relative change. The claim is accepted only if the improvement exceeds both a
configured minimum effect size and the measured noise. Results from shared CI runners are labelled as such;
BARC never publishes numbers it did not measure.

## Configurability

Repositories choose their commands and which are required; central policy can add mandatory steps (e.g. an
organization secret scanner) and deny network access. Neither layer can make a failed required step pass.
