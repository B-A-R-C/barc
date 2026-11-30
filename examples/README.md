# Configuration examples

Each directory contains a `.barc/config.yaml` for a realistic repository profile. All examples are validated
by the test suite (`ExampleConfigurationTests`) against both the BARC validator and
[`schemas/barc-config.v1.schema.json`](../schemas/barc-config.v1.schema.json), so they cannot silently drift
from the implementation.

| Example | Profile |
|---|---|
| [`minimal`](minimal/.barc/config.yaml) | The smallest valid file. Discovery only, no AI provider, nothing writable. |
| [`discovery-only`](discovery-only/.barc/config.yaml) | AI-assisted discovery with strict budget; BARC reports findings but never changes code. |
| [`dotnet-library`](dotnet-library/.barc/config.yaml) | A .NET library that allows low-risk changes as draft pull requests. |
| [`node-service`](node-service/.barc/config.yaml) | A Node.js service with event triggers, risk rules and two providers. |

[`policy/barc-policy.yaml`](policy/barc-policy.yaml) is an example **central operator policy**. It does not live in
a repository: pass it with `--policy` or `BARC_POLICY_FILE`. It is validated by the test suite against the validator
and [`schemas/barc-policy.v1.schema.json`](../schemas/barc-policy.v1.schema.json). Its model ids are placeholders.

> **Implementation status:** BARC 0.1 validates these files. Discovery, execution and pull request
> publishing are planned (see [`docs/roadmap/roadmap.md`](../docs/roadmap/roadmap.md)); enabling them today
> produces a `CFG0200` "not implemented" warning.

Repository configuration expresses what a repository *permits*. The operator's central policy can always
restrict it further and is never overridden by repository content
(see [`docs/architecture/configuration.md`](../docs/architecture/configuration.md)).
