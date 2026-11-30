# Observability and reporting

> **Status:** Implemented in 0.1: structured logging via `Microsoft.Extensions.Logging` to standard error with
> source-generated log methods; `--verbosity`; machine-readable JSON output for `barc version --json` and
> `barc config validate --json`. · Planned: telemetry conventions ([BARC-028](../roadmap/tasks/BARC-028.md)),
> run reports ([BARC-027](../roadmap/tasks/BARC-027.md)), engineering metrics
> ([BARC-097](../roadmap/tasks/BARC-097.md)), optional OTLP export ([BARC-107](../roadmap/tasks/BARC-107.md)).

Decision record: [ADR-0009](../decisions/0009-logging-telemetry-and-composition.md). Operational guidance:
[operations/logging-and-diagnostics.md](../operations/logging-and-diagnostics.md).

## Signals

| Signal | Mechanism | Audience | Durability |
|---|---|---|---|
| Logs | `ILogger` → stderr (console); `[LoggerMessage]` with stable event ids | Operators debugging a run | CI log retention |
| Traces | `ActivitySource("Barc")` | Operators, performance analysis | Only if an exporter is configured |
| Metrics | `Meter("Barc")` | Dashboards, alerting | Only if an exporter is configured |
| Audit log | Hash-chained entries in the state store ([BARC-023](../roadmap/tasks/BARC-023.md)) | Accountability, forensics | State store retention |
| Run report | JSON + Markdown per run ([BARC-027](../roadmap/tasks/BARC-027.md)) | Maintainers, tooling | Artifact / state store |

The audit log is the record of *decisions* (transitions, authorizations, spend). Logs and traces are diagnostic
and may be lost without affecting correctness.

## Conventions (planned, BARC-028)

- **Traces:** one root activity per run (`barc.run`), children per pipeline stage (`barc.analyze`,
  `barc.plan`, `barc.execute`, `barc.validate`, `barc.publish`) and per provider call (`barc.model.request`).
  Attribute names use the `barc.` prefix (`barc.run.id`, `barc.task.id`, `barc.finding.fingerprint`,
  `barc.provider.id`, `barc.model.id`, `barc.cost.kind`). Where OpenTelemetry semantic conventions exist for a
  concept (e.g. generative-AI client spans, HTTP), they are used in addition; verify the convention version at
  implementation time.
- **Metrics:** counters and histograms with low-cardinality tags only (provider, model tier, activity, outcome).
  Task ids, fingerprints and paths are never metric tags.
- **Log event ids:** ranges per module, stable once released.
- **Redaction:** credentials are never logged. Untrusted strings (file content, model output, PR text) are
  logged only at `Debug`/`Trace`, length-bounded and escaped; never interpreted as format strings.

## Run report

Each run produces a versioned JSON document and a Markdown rendering (used as the GitHub job summary and PR
body sections). Planned top-level structure:

```json
{
  "schema_version": 1,
  "run": { "id": "…", "trigger": "schedule", "started_at": "…", "finished_at": "…", "outcome": "completed" },
  "snapshot": { "commit": "<sha>", "config_sha256": "…", "policy_sha256": "…", "barc_version": "…" },
  "findings": { "new": 4, "duplicates": 9, "suppressed": 2, "items": [ … ] },
  "tasks": [ { "id": "task-…", "state": "review", "risk": "low", "attempts": 1, "proposal": "…" } ],
  "validation": [ … ],
  "usage": { "by_provider": [ { "provider": "…", "input_tokens": 0, "output_tokens": 0 } ] },
  "costs": [ { "scope": "run", "kind": "reported", "amount": "1.42", "currency": "USD", "price_table": "2026-11" } ],
  "failures": [ { "stage": "validate", "task_id": "…", "reason": "…", "retryable": false } ]
}
```

Rules: costs always carry their `kind`; reports never contain credentials or full untrusted output (only
hashes and bounded excerpts); every number in the Markdown rendering comes from the JSON document.

## Engineering metrics

Planned in [BARC-097](../roadmap/tasks/BARC-097.md). Computed from the state store over a window (default: 30
days), per repository.

| Metric | Definition |
|---|---|
| Accepted improvements | Tasks reaching `Completed` in the window |
| Rejected proposals | Tasks reaching `Rejected` from `Review` in the window |
| Acceptance rate | accepted ÷ (accepted + rejected-from-review) |
| Validation success rate | attempts whose validation outcome is `passed` ÷ attempts that reached validation |
| Failed execution rate | attempts ending `Failed` during `Executing` ÷ attempts started |
| Reverted changes | Completed proposals whose commits were reverted on the default branch within 30 days (detected by revert commits referencing the `Barc-Task` trailer) |
| Cost per accepted improvement | Σ reported cost of *all* tasks in the window ÷ accepted improvements (includes the cost of rejected and failed work) |
| Average task duration | mean and median wall-clock from `Authorized` to `Review` |
| Time to human decision | median from `Review` to `Completed`/`Rejected` |
| Duplicate finding ratio | duplicate findings ÷ all findings produced by analyzers and AI discovery |
| Budget utilization | committed ÷ limit per scope and period |

## Metrics deliberately avoided

Lines of code changed, number of pull requests opened, number of findings produced and tokens consumed are not
reported as success measures. They reward churn and volume rather than accepted, durable improvements. Volume
figures appear only as inputs (e.g. cost) or as warnings (e.g. high duplicate ratio).

## Retention

`logging.retention` (default `30d`) is the retention BARC requests from integrations that store its reports and
logs (e.g. workflow artifact retention). The audit log and budget ledger are retained for at least the current
and previous budget periods regardless, because budget enforcement depends on them; longer retention is an
operator decision documented in [operations/deployment.md](../operations/deployment.md).
