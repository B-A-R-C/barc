# Product vision

> **Status:** Vision and scope. Feature availability is tracked in the table in §6 and in
> [IMPLEMENTATION_STATUS.md](../../IMPLEMENTATION_STATUS.md).

## 1. Vision

Software repositories decay quietly: tests rot, duplication grows, dependencies age, documentation drifts and
known problems wait for someone to have time. **BARC — Broad Autonomous Repository Care** is an open-source system
that continuously looks after repositories: it finds concrete improvement opportunities, turns them into bounded
tasks, implements the ones it is allowed to, proves them with deterministic validation and proposes them for
human review.

BARC's defining property is **bounded autonomy**: it acts on its own initiative, but only inside explicit
boundaries of security, authorization, quality and budget, and it always leaves an auditable trail of why it
did what it did. Autonomy never means authority: BARC proposes; humans and explicit policy decide.

## 2. Goals

1. **Proactive and reactive care.** Discover technical debt, duplication, weak tests, correctness and security
   issues, performance problems, obsolete code and documentation gaps; react to CI failures, dependency changes,
   advisories and explicit requests.
2. **Evidence over assertion.** Every finding carries verifiable evidence; every proposal carries machine-readable
   validation results. An agent's claim of correctness is never evidence.
3. **Safe by construction.** Untrusted repository content cannot raise BARC's privileges, reach its credentials or
   change its policy. High-risk changes always require independent human authorization.
4. **Cost-aware.** Hard, fail-closed budgets at every scope; spending decisions are explainable; no work is
   created to consume credits.
5. **Provider- and platform-independent.** Interchangeable AI providers; GitHub first, others later; repositories in
   any language.
6. **Low-noise.** Few, high-value proposals that are easy to review. Rejections are remembered.
7. **Operable by individuals and enterprises.** Zero infrastructure for a single maintainer; central policy,
   auditability and telemetry for organizations.

## 3. Non-goals

- **Merging changes automatically** ([ADR-0012](../decisions/0012-no-automatic-merge.md)).
- **Replacing code review or human judgement**; BARC's own AI review is advisory.
- **Being a general-purpose agent platform or chat assistant.**
- **Replacing linters, SAST tools or dependency bots**; BARC consumes their results (e.g. SARIF) and acts on them.
- **Hosting a multi-tenant SaaS** before 1.0.
- **Guaranteeing that proposed changes are correct.** BARC guarantees that proposals passed the validation the
  repository configured and that limits were enforced.
- **Inferring provider credit balances or billing eligibility** without a documented API.

## 4. Target users

| User | Needs | How BARC serves them |
|---|---|---|
| Individual maintainer | Keep a side project healthy with little time and a small budget | Single workflow file, strict monthly budget, a few draft PRs per week |
| Open-source maintainer team | Triage debt, keep dependencies and docs current, respect contributor trust | Draft PRs with evidence; rejection memory; CODEOWNERS-aware review |
| Professional development team | Continuous reduction of debt without disrupting feature work | Risk rules for sensitive paths; validation gates; churn guard |
| Platform / enterprise engineering | Governed AI adoption across many repositories | Central policy, organization budgets, audit log, telemetry, self-hosted runners |

## 5. Core use cases

1. **Scheduled discovery report.** Weekly run produces a ranked findings report without changing code.
2. **Low-risk improvement proposals.** Policy auto-authorizes low-risk plans (e.g. removing dead code covered by
   tests); BARC opens draft PRs with validation evidence.
3. **CI failure investigation.** On a failing default-branch build, BARC investigates and reports a diagnosis;
   optionally proposes a fix for human authorization.
4. **Security advisory response.** A dependency advisory triggers analysis of exposure and a proposed update with
   test results.
5. **Explicit maintenance tasks.** Maintainers declare recurring tasks in `.barc/tasks/` ("keep API docs in sync").
6. **Manual engineering request.** A maintainer labels an issue; BARC plans the work and waits for approval.

## 6. Feature overview

| Feature | Status | Milestone |
|---|---|---|
| Repository configuration with hostile-input validation (`barc config validate`) | **Implemented (0.1)** | M0 |
| Task lifecycle state machine with actor rules | **Implemented (0.1, in-memory)** | M0 |
| Central policy, effective policy, path matching, task definitions | Planned | M1 |
| Persistence, audit log, idempotency, resumable runs, run reports | Planned | M2 |
| Deterministic analysis and SARIF import (`barc analyze`) | Planned | M3 |
| Budget ledger and enforcement | Planned | M4 |
| AI providers (Anthropic, OpenAI direct APIs) | Planned | M5 |
| AI-assisted discovery, prioritization, planning, authorization | Planned | M6 |
| Sandboxed execution and validation | Planned | M7 |
| GitHub App publishing of draft PRs (**MVP**) | Planned | M8 |
| Autonomous scheduling and reactive workflows | Planned | M9 |
| Review integrations (GitHub reviews, webhook, HAIRS) | Planned | M10 |
| Hardening, supply-chain attestation, external review | Planned | M11 |
| 1.0 stable release | Planned | M12 |

See the [roadmap](../roadmap/roadmap.md) for scope and acceptance criteria.

## 7. Relationship to HAIRS

HAIRS — Human <> AI Review System — is an independent project for rigorous review and approval workflows. BARC can
use HAIRS as one of several review integrations, but neither project depends on the other
([review-systems.md](../integrations/review-systems.md)).
