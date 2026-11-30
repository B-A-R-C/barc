---
id: BARC-058
title: "Structured output enforcement and validation of model responses"
milestone: M5
priority: high
status: planned
dependencies: [BARC-049, BARC-050]
optional_dependencies: []
complexity: medium
risk: medium
---

# BARC-058: Structured output enforcement and validation of model responses

Milestone: [M5 — AI Provider Integration](../roadmap.md#m5)

## Problem statement

Model output drives findings, plans and tool calls. Free text cannot be trusted to have the expected shape, and
providers differ in how (or whether) they constrain output to a schema.

## Objective

Enforce structured output: every model response that BARC acts on is parsed and validated against a versioned
JSON schema, with bounded repair attempts and explicit failure.

## Detailed implementation requirements

1. Versioned output schemas as embedded resources (findings, plans, tool arguments).
2. If the model declares `StructuredOutput`, pass the schema; regardless, **always** validate the result locally.
3. Validation failure ⇒ at most one repair attempt (configurable, default 1) with the validation errors, through
   the gateway (budgeted); then fail with `InvalidModelOutput`.
4. Parsing limits: maximum size, depth and string lengths; reject duplicate JSON keys.
5. Successfully validated output is mapped to domain types; unknown properties rejected.
6. Validation outcome and repair attempts recorded in telemetry and the run report.
7. Choose a JSON Schema implementation: evaluate promoting the test-only JsonSchema.Net to runtime (ADR-0004
   review) versus a small hand-written validator for the subset BARC uses; document the decision.

## Relevant components

- `src/Barc.Core/Providers/StructuredOutput/`, schemas under `src/Barc.Core/Schemas/`.

## Proposed approach

Treat model output exactly like untrusted configuration: strict, bounded, fail-closed.

## Expected artifacts

- Validator, schemas, mapping, tests using the scripted provider.

## Acceptance criteria

- [ ] Invalid output followed by valid repair is accepted; two invalid outputs fail with `InvalidModelOutput`.
- [ ] Duplicate keys, excessive depth and oversized strings are rejected.
- [ ] Repair attempts consume budget through the gateway.
- [ ] Dependency decision recorded (ADR or ADR-0004 amendment).

## Required tests

- Schema conformance cases per schema; malformed JSON; repair flow; limits.

## Security considerations

Prevents malformed or adversarial output from reaching business logic; limits stop resource exhaustion.

## Documentation updates

- `docs/architecture/ai-providers.md` — structured output.
- `docs/architecture/validation.md` — distinction between output validation and change validation.

## Dependencies

- **Blocking** (must be done first):
  - [BARC-049](BARC-049.md) — Provider abstraction: capabilities, model descriptors and request/response contracts
  - [BARC-050](BARC-050.md) — Deterministic scripted fake provider
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.

