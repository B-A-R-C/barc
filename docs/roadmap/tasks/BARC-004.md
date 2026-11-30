---
id: BARC-004
title: "Repository configuration schema v1, loader and validator"
milestone: M0
priority: high
status: done
dependencies: [BARC-002, BARC-003]
optional_dependencies: []
complexity: medium
risk: medium
---

# BARC-004: Repository configuration schema v1, loader and validator

Milestone: [M0 — Project Foundation](../roadmap.md#m0)

## Problem statement

Repository configuration is untrusted input that controls what BARC may do; a lenient or exploitable parser would let repository content escalate BARC's authority.

## Objective

Implement schema v1 of `.barc/config.yaml` with a fail-closed loader, hostile-input defenses and semantic validation.

## Detailed implementation requirements

1. Loader stages: size limit (256 KiB), strict UTF-8, YAML security scan, strict schema-bound deserialization, semantic validation, immutable model.
2. Reject anchors/aliases/merge keys, explicit tags, duplicate and complex keys, multiple documents, non-mapping roots, depth > 16, credential-like values.
3. Unknown keys are errors; every diagnostic has a stable code, dotted path and line/column where available.
4. Semantic rules: schema version, enums, durations, ranges, budget nesting, currency, path pattern safety, protected paths, command argument vectors, references, capability dependencies, provider ⇒ budget limits, auto-authorization ceiling, honest CFG0200 warnings.
5. JSON Schema `schemas/barc-config.v1.schema.json` and examples consistent with the validator.

## Relevant components

`src/Barc.Configuration` — `ConfigurationLoader`, `Yaml/`, `Validation/`, `Diagnostics/`, `Model/`; `schemas/`; `examples/`.

## Proposed approach

Scan the YAML event stream before deserializing (so expansion never happens) and record node locations for diagnostics; keep raw DTOs internal ([ADR-0005](../../decisions/0005-repository-configuration-format.md)).

## Expected artifacts

- `src/Barc.Configuration/**`
- `schemas/barc-config.v1.schema.json`
- `examples/*/.barc/config.yaml`, `.barc/config.yaml`

## Acceptance criteria

- [x] All examples and BARC's own config are valid under both validator and JSON Schema.
- [x] Hostile inputs are rejected with the documented codes.
- [x] Schema and validator agree on a corpus of invalid documents.

## Required tests

- `YamlSecurityTests`, `ConfigurationValidationTests`, `DurationParserTests`, `ExampleConfigurationTests` (105 tests, passing).

## Security considerations

Central policy (BARC-013/014) is still required to make repository configuration strictly narrowing in practice; until then built-in ceilings apply.

## Documentation updates

- `docs/architecture/configuration.md`, `docs/operations/configuration-reference.md`

## Dependencies

- **Blocking** (must be done first):
  - [BARC-002](BARC-002.md) — .NET solution, shared build settings, analyzers and central package management
  - [BARC-003](BARC-003.md) — Core domain skeleton: task lifecycle state machine and finding model
- **Optional** (useful, not required):
  - None.

## Definition of Done

- All acceptance criteria above are met and verified by the listed tests.
- `dotnet build -c Release` and `dotnet test --solution Barc.slnx` pass with zero warnings; `dotnet format --verify-no-changes` is clean.
- Security considerations above are addressed or explicitly recorded as follow-up tasks.
- Documentation listed above is updated and distinguishes implemented from planned behavior.
- `docs/roadmap/tasks.json`, this file's `status` and `IMPLEMENTATION_STATUS.md` are updated.
- Glob matching semantics are deliberately out of scope (BARC-011).
