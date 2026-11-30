# Review system integrations

> **Status:** Implemented in 0.1: validation of the `review` configuration section (`required_approvals` 1–10;
> `integrations` from `github`, `hairs`, `webhook`) and the lifecycle rules that agents can never authorize or
> complete tasks. · Planned: the review gateway and all adapters ([BARC-098](../roadmap/tasks/BARC-098.md) …
> [BARC-102](../roadmap/tasks/BARC-102.md)). Today no review system is contacted.

Decision record: [ADR-0015](../decisions/0015-independent-review-integration.md). Related:
[ADR-0012 No automatic merging](../decisions/0012-no-automatic-merge.md),
[task-lifecycle.md](../architecture/task-lifecycle.md).

## Role of review in BARC

BARC proposes; others decide. A task in `Review` waits for decisions from configured review systems. Decisions
feed back into the lifecycle (approved and merged → `Completed` via an `External` platform event; changes
requested → `Planned` for a new, re-authorized attempt; rejected → `Rejected` with the fingerprint remembered).
BARC itself never merges (ADR-0012).

```mermaid
sequenceDiagram
  participant B as BARC controller
  participant G as Review gateway
  participant S as Review system(s)
  participant H as Human reviewer
  B->>G: ReviewRequest(change set ref, plan, evidence, validation, risk, cost)
  G->>S: submit (adapter-specific)
  S->>H: present for review
  H-->>S: decision
  S-->>G: ReviewDecision(kind, reviewer, reviewer kind, independence)
  G->>G: apply independence rules
  G-->>B: aggregated status per requirement
```

## Gateway contract (planned)

A **review request** contains: request id, task id, repository and proposal reference (e.g. PR URL and head
commit), the exact `change_set_sha256`, the plan, evidence, validation results, risk assessment with
classification reasons, cost summary, and the identity of the producing agent session, model configuration and
provider account.

A **review decision** contains: request id, decision (`approved`, `changes-requested`, `rejected`, `pending`),
reviewer identity, reviewer kind (`human`, `ai`, `system`), an independence statement (which producer
identities the reviewer is distinct from), timestamp, the `change_set_sha256` reviewed, and optional comments.

A decision for a different `change_set_sha256` than the current proposal is stale and ignored.

## Independence rules (enforced by BARC, not by adapters)

1. A decision by the same agent session, the same model configuration, or the same provider account that
   produced the change **never** counts as approval.
2. AI reviews (including BARC's own advisory review, [BARC-102](../roadmap/tasks/BARC-102.md)) are **advisory**.
   Central policy may allow an independent AI review to satisfy a requirement only for `low` risk; repository
   configuration cannot enable this.
3. `high` and `critical` risk always require at least one human approval, in addition to whatever the platform
   requires.
4. `review.required_approvals` counts distinct qualifying reviewers; the effective value is the maximum of the
   repository setting and central policy (stricter wins).
5. Approval is necessary but not sufficient for `Completed`: the change must actually be merged by a human on
   the platform.

## Adapters

### GitHub reviews, CODEOWNERS and branch protection ([BARC-099](../roadmap/tasks/BARC-099.md))

Uses the platform as the review system: PR reviews provide decisions; CODEOWNERS and branch protection / rulesets
determine required reviewers. BARC reads these requirements to report what is outstanding and refuses to
represent a proposal as ready when required reviews are missing. It never modifies branch protection, CODEOWNERS
or rulesets (`.github/**` is a protected path). Reviews by the BARC App identity are ignored.

### Signed webhook ([BARC-100](../roadmap/tasks/BARC-100.md))

For enterprise approval systems: BARC POSTs the review request to an operator-configured endpoint and accepts
decisions on a callback or by polling. Requests and responses are signed (HMAC with a key from central policy,
with timestamp and replay protection); unsigned or stale messages are rejected. Endpoint URLs come from central
policy only, never from repository configuration.

### HAIRS — Human <> AI Review System ([BARC-101](../roadmap/tasks/BARC-101.md))

HAIRS is an independent project responsible for rigorous review, risk assessment, verification and approval
workflows.

- **BARC works without HAIRS** and HAIRS works without BARC. Neither depends on the other's code.
- Integration is **contract-first**: the request/decision contract above is specified as a versioned document
  agreed with the HAIRS project before any adapter is written. Until HAIRS publishes its API, BARC-101 delivers the
  specification only.
- HAIRS decisions are subject to the same independence rules; a HAIRS AI verdict is advisory unless a human in
  HAIRS approved, as stated in the decision's reviewer kind.

### Custom systems

Anything else integrates through the webhook adapter or a new adapter implementing the gateway port
([architecture/extensibility.md](../architecture/extensibility.md)).

## Failure behavior

Unreachable review systems leave tasks in `Review` (`pending`); they never default to approval. Timeouts only
produce reminders or, after a configured period, `Deferred`/`Superseded` handling by maintainers.
