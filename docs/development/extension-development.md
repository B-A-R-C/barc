# Extension development

> **Status:** Planned. BARC 0.1 has **no extension points**: none of the contracts below exists in code yet.
> Extension contracts are **not stable before 1.0**; they are frozen by [BARC-111](../roadmap/tasks/BARC-111.md).
> This page describes the intended model so that contributors can design adapters consistently.

## Principles

- **Ports in `Barc.Core`, adapters outside.** Each extension point is an interface (a *port*) in `Barc.Core`;
  implementations (*adapters*) live in their own assembly when they bring dependencies or credentials
  ([ADR-0003](../decisions/0003-dotnet-platform-and-assembly-layout.md)).
- **Capabilities as data.** Adapters declare what they support; callers request capabilities and fail clearly if
  none is available. No caller branches on an adapter's name.
- **Extensions never widen policy.** An extension cannot grant itself paths, network access, budget or approval
  authority. Policy is evaluated by the controller around every extension call
  ([ADR-0006](../decisions/0006-central-policy-precedence.md)).
- **Untrusted output.** Everything an extension returns (findings, model responses, review decisions from
  external systems) is validated before use.
- **Compiled-in first.** Initial extensions ship in this repository and are composed in `Barc.Cli`. Loading
  third-party plugin assemblies at runtime is not planned before 1.0, because it would run unreviewed code inside
  the trusted controller.

## Planned extension points

| Extension point | Purpose | Trust side | Defining task | First implementations |
|---|---|---|---|---|
| Analyzer | Produce structured findings from a read-only repository snapshot | Controller (read-only, no execution) | [BARC-034](../roadmap/tasks/BARC-034.md) | [BARC-035](../roadmap/tasks/BARC-035.md)–[BARC-039](../roadmap/tasks/BARC-039.md) |
| AI provider | Model requests with tool calling, structured output and usage reporting | Controller | [BARC-049](../roadmap/tasks/BARC-049.md) | [BARC-050](../roadmap/tasks/BARC-050.md), [BARC-054](../roadmap/tasks/BARC-054.md), [BARC-055](../roadmap/tasks/BARC-055.md) |
| Source control platform | Read repository state, publish branches and proposals, report status | Controller (publish job) | [BARC-081](../roadmap/tasks/BARC-081.md) | [BARC-082](../roadmap/tasks/BARC-082.md)–[BARC-086](../roadmap/tasks/BARC-086.md) |
| Review gateway | Request and observe independent reviews | Controller | [BARC-098](../roadmap/tasks/BARC-098.md) | [BARC-099](../roadmap/tasks/BARC-099.md)–[BARC-102](../roadmap/tasks/BARC-102.md) |
| Sandbox backend | Run untrusted commands in an isolated environment | Boundary (controller drives runner) | [BARC-070](../roadmap/tasks/BARC-070.md) | [BARC-071](../roadmap/tasks/BARC-071.md) |
| State store | Durable tasks, findings, ledger, journal | Controller | [BARC-022](../roadmap/tasks/BARC-022.md) | SQLite |

## Analyzers (planned)

An analyzer receives a read-only workspace view restricted by path policy and returns findings with evidence. It
must be deterministic for a given snapshot (same input → same findings and fingerprints), must not execute
repository code or access the network, and must respect file size and count limits provided by the workspace.
Findings without evidence are rejected by finding intake ([BARC-060](../roadmap/tasks/BARC-060.md)).

**Choosing fingerprint inputs** (implemented, [fingerprint v1](../architecture/discovery-and-planning.md#fingerprint-algorithm-v1-normative)):

- `producer`: a stable `<analyzer>/<rule>` id that never changes once released (`barc.markers/todo`). Imported
  results use `sarif:<tool>/<ruleId>`.
- `path` and `symbol`: the primary location without line numbers. Prefer a symbol when the language has one, so
  that edits elsewhere in the file do not create a new identity.
- `evidence`: derive it from what makes *this* occurrence distinct, using `EvidenceKeys`:
  - code-based findings: `EvidenceKeys.FromCodeExcerpt(code)` over the offending code, so reformatting is ignored
    but a real code change produces a new finding;
  - structured findings: `EvidenceKeys.FromParts(...)`, e.g. `("npm", "left-pad", "<1.3.0")` for a dependency
    advisory or `("../missing.md")` for a broken link.
- Never use model-written prose, timestamps, run ids or absolute paths as inputs: they make every run "new".

## Providers (planned)

A provider adapter translates BARC's provider-neutral request contract into one vendor API. It must report token
usage as returned by the vendor, classify errors (retryable, rate-limited, permanent, authentication), honor
cancellation, and be callable only through the metered gateway ([BARC-056](../roadmap/tasks/BARC-056.md)). It must
not embed model names or prices. See [AI providers](../architecture/ai-providers.md).

## Platform and review adapters (planned)

Platform adapters must use least-privilege credentials per operation and must be safe against replayed or forged
events. Review adapters must report reviewer identity and kind so that BARC can enforce independence rules
([ADR-0015](../decisions/0015-independent-review-integration.md)). See [GitHub integration](../integrations/github.md)
and [review systems](../integrations/review-systems.md).

## Sandbox backends (planned)

A sandbox backend provides an isolated environment for the runner: no secrets, network disabled unless policy
allows a specific command, CPU/memory/disk/process limits, a read-only base image and guaranteed cleanup.
See [agent execution](../architecture/agent-execution.md).

## Testing extensions

Each port will ship a reusable conformance test suite that adapters must pass (for providers:
[BARC-059](../roadmap/tasks/BARC-059.md), opt-in against live services). Unit tests use hand-written fakes such as
the scripted provider ([BARC-050](../roadmap/tasks/BARC-050.md)).
