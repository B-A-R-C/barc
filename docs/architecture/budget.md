# Budget architecture

> **Status:** Implemented: `Money` (currency-safe amounts, no implicit conversion) and `CostKind`
> (`Estimated` / `Reported` / `Billed`) in 0.1; the usage and cost model — `TokenUsage`, `UsageDimension`,
> `CostRecord`, `CostSummary` ([BARC-041](../roadmap/tasks/BARC-041.md)); validation of the `budget` configuration section
> (non-negative limits, nesting `per_task ≤ per_run ≤ daily ≤ monthly`, token limits, timeouts,
> `reserve_fraction`, and the rule that enabling a provider requires `per_task` and `monthly` limits).
> · Implemented: the append-only ledger with reservations ([BARC-043](../roadmap/tasks/BARC-043.md)).
> · Implemented: budget scopes ([BARC-044](../roadmap/tasks/BARC-044.md)) and price tables ([BARC-042](../roadmap/tasks/BARC-042.md)).
> · Planned: funding sources, governor, reports, exhaustion defenses
> ([BARC-045](../roadmap/tasks/BARC-045.md) … [BARC-048](../roadmap/tasks/BARC-048.md),
> [BARC-093](../roadmap/tasks/BARC-093.md), [BARC-094](../roadmap/tasks/BARC-094.md)). BARC 0.1 spends nothing.

Decision record: [ADR-0011](../decisions/0011-fail-closed-budget-enforcement.md).

## Principles

1. **Fail closed.** When BARC cannot bound the cost of an action, it does not perform it.
2. **Reserve before spend.** Limits hold under concurrency and crashes because capacity is reserved, durably,
   before any provider call.
3. **Honest numbers.** Every figure is labelled with its `CostKind`. Estimates are never shown as charges.
4. **No work for the sake of spending.** Available budget or expiring credits never lower the value threshold
   for work.

## Cost kinds

| Kind | Source | Trust | Used for |
|---|---|---|---|
| `Estimated` | BARC: token counts × operator price table | Lowest | Reservations, planning, prioritization |
| `Reported` | Usage returned by the provider for a request, priced by the price table | Medium | Ledger commits, run reports |
| `Billed` | Provider billing record or invoice via a documented integration | Highest | Reconciliation (optional, provider-specific) |

A `Reported` cost still depends on BARC's price table; only `Billed` reflects what the provider actually charged.
Reports show all available kinds side by side and never sum different kinds.

### Usage and cost model (implemented)

**`TokenUsage`** records usage with five components. Each is a non-negative count or `null`, where `null` means
"not reported" and is **never** treated as zero:

| Component | Meaning | In `Total`? |
|---|---|---|
| `InputTokens` | Input billed at the regular rate (excluding cache reads and writes) | yes |
| `CachedInputTokens` | Input read from a prompt cache | yes |
| `CacheWriteTokens` | Input written to a prompt cache | yes |
| `OutputTokens` | All generated tokens, including reasoning | yes |
| `ReasoningTokens` | Reasoning subset of output (informational; cannot exceed output) | no — already in output |

The components must not overlap. Providers report usage differently: some include cached tokens in their input
count, some report reasoning separately. Each provider adapter must therefore normalize to this contract,
verified against current vendor documentation. A request without prompt caching reports the cache components as
`0`. `Total` is `null` if any summed component is unknown, so an unknown count can never pass a token limit by
accident. Adding two usages keeps unknown components unknown.

**`UsageDimension`** names what a price table can price: `input`, `output`, `cached-input`, `cache-write`,
`reasoning`, `request`. `TokenUsage.Quantity(dimension)` returns the quantity, and a request counts as 1.
Prices are therefore not tied to a fixed set of properties ([BARC-042](../roadmap/tasks/BARC-042.md)).

**`CostRecord`** is one cost observation: kind, amount, optional usage, provider, model, price table version,
time and source. Its constructor enforces three rules: amounts are never negative, `Estimated` records must name
the price table version they were computed from, and `Billed` records must name the billing integration that
supplied them.

**`CostSummary`** totals records per (kind, currency) into `CostBucket`s. Its API has no method that could total
across kinds or currencies, and `Money` throws on cross-currency arithmetic.

## Ledger

> **Status:** Implemented ([BARC-043](../roadmap/tasks/BARC-043.md)): `IBudgetLedger` and the `BudgetLedger` engine in
> `Barc.Core.Budget`, with in-memory and SQLite storages. Not yet wired to provider calls; the metered gateway is
> [BARC-056](../roadmap/tasks/BARC-056.md).

The ledger is an append-only sequence of entries in the state store database
([persistence-and-recovery.md](persistence-and-recovery.md)). Entries are never updated or deleted; SQLite triggers
enforce this.

| Entry | Written by | Meaning |
|---|---|---|
| `Initialized` | Operator (human) | The ledger may be used. Until then, and again after state loss, **every reservation is denied**. |
| `Reserved` | `TryReserveAsync` | Worst-case amount (an estimate) held in every listed scope, with a lease expiry. |
| `Committed` | `CommitAsync` | Actual reported or billed cost; closes the reservation. If larger than reserved, recorded in full and flagged **overrun**. |
| `Released` | `ReleaseAsync`; operator `ReleaseExpiredAsync` | Unused reservation returned; closes it. Expired reservations can only be released by an operator, with a reason. |
| `Expired` | Next successful operation touching the scope | Lease passed without commit or release. Still counts as spent. |
| `Adjusted` | Operator | Signed correction, e.g. after billing reconciliation. |
| `OverrunAcknowledged` | Operator | Unblocks a scope blocked by an overrun. |

**Balance of a scope** = Σ committed actual costs + Σ open reservations (including expired ones) + Σ adjustments.
A reservation succeeds only if, for **every** requested scope, `spent + amount ≤ limit`, the scope's currency matches,
and the scope is not overrun-blocked. Limits arrive with each request (budget policy, [BARC-044](../roadmap/tasks/BARC-044.md));
the ledger only guarantees consistent accounting.

```mermaid
stateDiagram-v2
  [*] --> Active : TryReserve (fits every scope)
  Active --> Closed : Commit (actual cost; overrun blocks the scopes)
  Active --> Closed : Release (unused)
  Active --> Expired : lease passes (still counts as spent)
  Expired --> Closed : late Commit (reconciliation)
  Expired --> Closed : operator ReleaseExpired (actor + reason)
  Closed --> [*]
```

Guarantees:

- **Atomic across scopes.** Each operation is one session: a SQLite `BEGIN IMMEDIATE` transaction or an exclusive
  in-memory session. The balance check and the append it justifies cannot be separated by another writer. A
  reservation that does not fit every scope appends nothing. Test: 100 concurrent reservations against room for
  10 yield exactly 10.
- **Idempotent.** Every operation takes an idempotency key. Its outcome, denials included, is stored with a hash of
  the request. A replay returns the original outcome and appends nothing; reusing a key for a different request
  raises `IdempotencyKeyReusedException`.
- **Fail closed.** Expired leases count as spent, because the call may have happened. An uninitialized ledger denies
  everything. Currencies are never converted: a mismatch denies the reservation or rejects the commit. Commits
  must be reported or billed costs, never estimates.
- **Clock-independent correctness.** Time only decides when a lease counts as expired, and expiry never frees budget.

```mermaid
sequenceDiagram
  participant A as Activity (e.g. planner)
  participant G as Metered gateway (planned, BARC-056)
  participant L as Budget ledger
  participant P as Provider adapter
  A->>G: SendAsync(request, budget context)
  G->>G: price lookup (unknown ⇒ refuse)
  G->>G: worst case = input tokens + max output tokens
  G->>L: TryReserve(worst case, all scopes)
  alt any scope insufficient, overrun-blocked or ledger uninitialized
    L-->>G: ReservationDenied (reason, scope, remaining)
    G-->>A: BudgetExceeded (no call made)
  else reserved
    L-->>G: Reservation
    G->>P: request
    P-->>G: response + reported usage
    G->>L: Commit(reported cost) — closes the reservation
    G-->>A: response
  end
  Note over G,L: No usage reported ⇒ commit the full reservation, flag model degraded (BARC-056)
  Note over L: Crash before commit ⇒ lease expires and keeps counting as spent
```

An overrun (reported cost greater than the reservation) is committed in full and blocks every scope of the
reservation until an operator acknowledges it (implemented). The gateway will additionally stop using that model
for the rest of the run ([BARC-056](../roadmap/tasks/BARC-056.md)).

## Scopes and periods

> **Status:** Implemented ([BARC-044](../roadmap/tasks/BARC-044.md)): `BudgetPlanner` derives the scopes and
> limits of a call, and `BudgetGate` reserves money and tokens against them. Provider and organization scopes are
> implemented and planned only when central policy sets `providers[].budget.limits` or
> `organization.budget.limits` (additive schema v1 keys).

Every provider call reserves its worst case in **every** scope that contains it. The ledger accepts the
reservation only if all of them have room:

```mermaid
flowchart TD
  ORG["organization / UTC day, month<br/>organization.budget.limits (central, optional)"] -.-> PROV
  ORG -.-> MONTH
  PROV["provider / UTC day, month<br/>providers[].budget.limits (central, optional)"] -.-> RUN
  MONTH["repository / UTC month<br/>limits.monthly"] --> DAY["repository / UTC day<br/>limits.daily"]
  DAY --> RUN["run<br/>limits.per_run"]
  RUN --> TASK["task<br/>limits.per_task"]
  RUN -.-> TRUN["tokens / run<br/>tokens.per_run"]
  TASK -.-> TTASK["tokens / task<br/>tokens.per_task"]
```

| Scope | Key | Limit | Planned |
|---|---|---|---|
| Task | `task:<task id>` | effective `per_task` | always |
| Run | `run:<run id>` | effective `per_run` | always |
| Day | `repository:<owner/name>/day:<yyyy-MM-dd>` | effective `daily`, reduced for proactive work | always |
| Month | `repository:<owner/name>/month:<yyyy-MM>` | effective `monthly`, reduced for proactive work | always |
| Provider | `provider:<id>/day:<yyyy-MM-dd>`, `provider:<id>/month:<yyyy-MM>` | central `providers[].budget.limits.{daily,monthly}` of the called provider, reduced for proactive work | per period, only if central policy sets it |
| Organization | `organization:<id>/day:<yyyy-MM-dd>`, `organization:<id>/month:<yyyy-MM>` | central `organization.budget.limits.{daily,monthly}`, reduced for proactive work | per period, only if central policy sets it |
| Tokens per task / run | `tokens/task:<id>`, `tokens/run:<id>` | `tokens.per_task`, `tokens.per_run` | only if set |

- **Effective limits** come from the effective policy ([BARC-014](../roadmap/tasks/BARC-014.md)): the minimum of
  central policy, matching per-repository overrides and repository configuration. A money limit that **no layer
  sets is zero**, so an enabled provider without, say, a `per_run` limit anywhere cannot spend at all.
- **Periods are UTC.** A day is `[00:00, 24:00)` UTC and a month is the UTC calendar month; local time zones are
  never used, so daylight-saving changes cannot create a double or missing budget. A call belongs to the period in
  which its reservation is made.
- **Repository day and month keys include the repository identity**, so repositories that share one state store
  never share a *per-repository* daily or monthly budget: central `budget.limits` are caps for each repository on
  its own.
- **Provider and organization keys do not include the repository**, so every repository that shares a ledger draws
  from the same total. The provider scope counts only calls to that provider (`BudgetContext.ProviderId`); the
  organization scope counts every call. Repositories that use *different* ledgers (state stores) cannot see each
  other's spending, so an organization total is only as wide as the ledger it lives in.
- **Shared totals come from central policy only.** Neither repository configuration nor a central per-repository
  override can set or lower them, because other repositories share them. Unlike per-repository limits, an unset
  shared total is *not* zero: it simply plans no scope, and the per-repository scopes still fail closed. Validation
  rejects per-repository, override and provider day/month limits above the organization total (`POL0112`).
- **Reserve fraction** applies to every day and month scope (repository, provider, organization): proactive work may
  use `limit × (1 − reserve_fraction)`, reactive work the full limit. The repository's `reserve_fraction` is used.
- **Tokens** are enforced through the same ledger in the unit `XTK`, which is never mixed with or converted to
  money. `BudgetGate` reserves money first, then tokens; if tokens are denied, the money reservation is released,
  so a denied call holds nothing. Denials name the exact scope and the remaining amount.
- Wall-clock and concurrency limits (`budget.execution`) are enforced by the execution governor
  ([BARC-046](../roadmap/tasks/BARC-046.md)).

### Reserve fraction

`reserve_fraction` holds back part of each period's repository budget for **reactive** work (CI failures,
security advisories). For day and month scopes, proactive discovery and improvements may use only
`limit × (1 − reserve_fraction)`, rounded down; reactive runs may use the full limit. Task and run limits are not
reduced. This prevents a busy discovery schedule from leaving no budget to respond to a broken build.

## Fail-closed rules

| Situation | Behavior |
|---|---|
| No price for the resolved model | Refuse the call |
| Request without a maximum output size | Refuse the call |
| Provider reports no usage | Commit the full reservation; mark degraded |
| Ledger missing (new or lost state store) | Every reservation is denied until an operator initializes the ledger (implemented, BARC-043) |
| Clock skew or period ambiguity | Attribute to the more restrictive period |
| Currency mismatch between price table and budget | Refuse; no implicit conversion (`Money` throws) |
| Provider enabled without `per_task` and `monthly` limits | Configuration invalid (implemented: `CFG0100`) |

## Price tables

> **Status:** Implemented ([BARC-042](../roadmap/tasks/BARC-042.md)): `PriceTableLoader` (`Barc.Configuration.Pricing`),
> `PriceTable` lookup and `CostEstimator` (`Barc.Core.Budget`). Not yet used for reservations: the metered gateway is
> [BARC-056](../roadmap/tasks/BARC-056.md).

Prices are operator-supplied data, never code. BARC ships **no** prices: the example
[`examples/policy/prices.yaml`](../../examples/policy/prices.yaml) uses clearly fictitious values, and a test checks that
production budget and pricing code contains no decimal literals.

- **Operator-only.** The file is referenced by the central policy (`price_table`, resolved relative to the policy
  file). A table inside the analyzed repository is rejected (`PRC0001`), and repository configuration has no
  price keys at all. Parsing uses the same hardened YAML pipeline as every BARC file, with a 1 MiB limit.
- **Format** ([`schemas/barc-prices.v1.schema.json`](../../schemas/barc-prices.v1.schema.json)): `schema_version`,
  an operator-chosen `version` that is recorded on every estimate, one `currency` for the whole table, and entries
  keyed by provider, model (opaque, compared ordinally) and billing model. Each entry has prices per million tokens
  for `input` and `output` (required) and optionally `cached_input`, `cache_write` and `reasoning`, plus an optional
  `per_request` charge.
- **Effective intervals** are half-open `[effective_from, effective_until)` in UTC. Timestamps must carry an
  explicit offset; `effective_until: null` means open-ended. Overlapping intervals for the same key are rejected
  with the location of the offending entry (`PRC0106`).
- **Lookup** (`IPriceTable.TryGetPrice`) returns the price in effect, or `Unknown` with a reason: `no-entry`,
  `not-yet-effective` or `expired`. Callers must treat any unknown as "no spend permitted".
- **Estimation** (`CostEstimator.Estimate`) produces an `Estimated` `CostRecord` that carries the table version. It is
  biased against under-estimation:
  - any unknown quantity in a billable dimension makes the estimate unknown;
  - a non-zero quantity in a dimension the price does not cover makes it unknown, never zero;
  - amounts are computed in `decimal` and rounded **up** to 6 decimal places.
  Reasoning tokens are part of output, so they cost the output price unless the table prices `reasoning`
  separately; then they use that price and the remaining output the output price.
- **Audit.** `PriceTable.SourceHash` (SHA-256 of the file) and `Version` identify exactly which prices were used.

## Funding sources and promotional credits

[BARC-045](../roadmap/tasks/BARC-045.md), [BARC-094](../roadmap/tasks/BARC-094.md). Operators may declare funding
sources per provider in central policy: kind (`api-usage`, `subscription`, `enterprise-contract`,
`promotional-credit`), an operator-entered amount, an expiry date and eligibility notes. BARC:

- tracks consumption *against the declared amount* using its own ledger — it does not know the real balance and
  says so in reports, unless a documented API provides it;
- never treats a subscription allowance, API credit or promotional credit as interchangeable with another;
- for credits nearing expiry, may **reorder** already-approved backlog — tasks that passed every value,
  confidence, risk and authorization gate — to run earlier. It never lowers thresholds, never generates
  additional discovery to "use up" credit, and never exceeds any limit.

## Inputs to prioritization

Selection under budget ([BARC-065](../roadmap/tasks/BARC-065.md), [discovery-and-planning.md](discovery-and-planning.md))
uses: expected benefit, estimated cost (`Estimated`, with uncertainty), risk, confidence, urgency, dependencies,
and available capacity in every applicable scope. A task is only selected if its *upper* cost estimate fits the
available capacity; otherwise it is `Deferred` or `Blocked` with the reason `budget`.

## Budget-exhaustion attack defenses

Attackers may try to make BARC burn budget (e.g. by opening many issues with the request label, pushing commits
that trigger runs, or planting huge files to inflate context). Defenses ([BARC-048](../roadmap/tasks/BARC-048.md)):

- per-trigger quotas and rate limits per period (event-triggered runs cannot consume the proactive budget, and
  vice versa thanks to the reserve fraction);
- events from untrusted actors (fork PRs, non-collaborators) never start provider-backed work;
- deduplication of deliveries and runs ([BARC-024](../roadmap/tasks/BARC-024.md), [BARC-088](../roadmap/tasks/BARC-088.md));
- bounded context assembly: file size limits and analysis scope limits ([BARC-032](../roadmap/tasks/BARC-032.md));
- per-task token limits and wall-clock limits;
- anomaly reporting when spend per accepted improvement rises sharply.

## Reports

[BARC-047](../roadmap/tasks/BARC-047.md). `barc budget status` and the budget section of run reports show, per
scope and period: limit, committed (reported), open reservations, expired reservations, remaining, the cost kind
of each figure, and the price-table version used. Declared funding sources show "consumption tracked by BARC" and
never an asserted provider balance.
