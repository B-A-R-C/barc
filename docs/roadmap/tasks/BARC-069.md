---
id: BARC-069
title: "barc discover and barc plan commands (dry run)"
milestone: M6
priority: medium
status: planned
dependencies: [BARC-040, BARC-062, BARC-066]
optional_dependencies: []
complexity: small
risk: low
---

# BARC-069: barc discover and barc plan commands (dry run)

Milestone: [M6 — Discovery and Planning](../roadmap.md#m6)

## Problem statement

Maintainers need to see what BARC would do before enabling execution: which findings it discovers, how it
prioritizes them and what plans it would propose — without any change to the repository.

## Objective

Add `barc discover` and `barc plan` commands that run the M6 pipeline as a dry run and produce reports.

## Detailed implementation requirements

1. `barc discover [--repo <path>] [--commit <sha>] [--ai|--no-ai] [--json] [--report <file>]`: snapshot,
   deterministic analysis ([BARC-040](BARC-040.md)), optional AI discovery ([BARC-062](BARC-062.md)), intake;
   prints findings and intake outcomes.
2. `barc plan [--task <id>|--top <n>] [--json]`: evaluation, risk, prioritization, planning for selected tasks;
   prints plans and authorization requirements.
3. Neither command writes to the repository, creates branches or calls platform APIs; state store writes are
   limited to findings/tasks/plans and can be disabled with `--ephemeral`.
4. AI usage only if enabled in effective policy and credentials available; otherwise a clear message and exit `4`
   or deterministic-only mode with `--no-ai`.
5. Output uses the CLI envelope and run report format; cost section always present.

## Relevant components

- `src/Barc.Cli/Commands/DiscoverCommand.cs`, `PlanCommand.cs`.

## Proposed approach

Thin commands over pipeline services; golden tests with the scripted provider and a fixture repository.

## Expected artifacts

- Commands, golden outputs, CLI reference entries.

## Acceptance criteria

- [ ] Running both commands leaves the repository working tree and git refs unchanged (test checks status and refs).
- [ ] `--no-ai` makes zero provider calls (verified via gateway counters).
- [ ] JSON output validates against the run report schema.

## Required tests

- Golden end-to-end runs; no-AI mode; missing credentials; ephemeral mode leaves no store.

## Security considerations

Dry-run commands still process untrusted content and may spend money; budget and policy apply identically.

## Documentation updates

- `docs/reference/cli.md` — `barc discover`, `barc plan`.
- `README.md` quick start (when released), `docs/product/vision.md` feature status.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-040](BARC-040.md) — barc analyze: local deterministic analysis with findings report
  - [BARC-062](BARC-062.md) — AI-assisted discovery pass with bounded context
  - [BARC-066](BARC-066.md) — Planner: bounded implementation plans with validation strategy
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.

