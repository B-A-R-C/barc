# Glossary

| Term | Definition |
|---|---|
| **Activity** | Kind of AI work: discovery, planning, implementation, review. Model selection is configured per activity. |
| **Actor** | The party performing an auditable action: human, system, agent, policy or external platform. |
| **Agent session** | One bounded model-driven tool loop executing an authorized plan. |
| **Attempt** | One execution of a task's plan; a task may have several attempts within retry policy. |
| **Authorization** | The lifecycle transition that permits execution of a specific plan revision; only humans or explicit policy rules can perform it. |
| **Baseline** | Validation results of the unmodified commit, used to detect regressions introduced by a change. |
| **Billing model** | How a provider account is paid: API usage, subscription, enterprise contract, self-hosted. Never interchangeable. |
| **Built-in invariants** | Rules compiled into BARC that no configuration can change (protected paths, human authorization for high risk, no auto-merge, fail-closed budgets). |
| **Central policy** | Operator-controlled policy outside the repository; repository configuration can only narrow it. |
| **Change set** | The diff produced by an attempt, extracted by the controller and checked against policy. |
| **Churn guard** | Rule preventing BARC from repeatedly modifying the same files for the same reason. |
| **Controller** | The trusted `barc` process that holds policy, credentials and state and makes all decisions. |
| **Billed cost** | A charge confirmed by a provider billing record or invoice through a documented integration; the only kind that reflects what was actually charged. |
| **Cost kind** | Estimated (computed by BARC), reported (from provider usage data) or billed (from billing records). Figures of different kinds are never added together. |
| **Effective policy** | Built-in invariants ∩ central policy ∩ repository configuration. |
| **Estimated cost** | A cost BARC computes from token counts and the operator's price table before or during work; used for reservations and planning, never shown as a charge. |
| **Evidence** | Verifiable support for a finding: tool output, code excerpt, measurement or (weakly) model assessment. |
| **Finding** | A structured, evidence-backed observation about a repository. Not a decision. |
| **Fingerprint** | Stable cross-run identity of a finding (`fp1:<sha256>`), used for deduplication and rejection memory. |
| **Funding source** | An operator-declared pool of money or credits with optional expiry. |
| **HAIRS** | Human <> AI Review System; independent optional review project. |
| **Ledger** | Append-only record of budget reservations, commits and releases. |
| **Metered gateway** | The only path to providers; reserves budget before and reconciles after every call. |
| **Plan** | Bounded description of how a task will be implemented and validated. |
| **Protected path** | Path BARC never modifies: `.barc/**`, `.github/**`, `**/.git/**`, `.gitmodules`, `**/.gitattributes`. |
| **Provider kind** | Integration style: direct API, agent SDK, coding CLI, hosted agent. |
| **Reported usage** | Token usage a provider returns for a request; priced with the price table it becomes a *reported* cost, which still depends on BARC's prices. |
| **Reservation** | Budget held for the worst-case cost of an operation before it starts. |
| **Run** | One invocation of the BARC pipeline for a repository snapshot and trigger. |
| **Sandbox runner** | Unprivileged `barc-runner` process in an isolated environment that executes untrusted work. |
| **Snapshot** | Commit SHA plus configuration hash that a run analyzes. |
| **Suppression** | Recorded decision not to propose a fingerprint again (rejection cooldown or maintainer "won't fix"). |
| **Task** | Unit of proposed work with an explicit lifecycle. |
| **Tier** | Abstract model capability class (economy, standard, frontier) mapped to concrete models by central policy. |
