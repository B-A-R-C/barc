# BARC documentation

Every page states whether it describes **implemented** behavior or **planned** design. When in doubt,
[IMPLEMENTATION_STATUS.md](../IMPLEMENTATION_STATUS.md) is authoritative.

## Product
- [Vision, goals, non-goals, users, use cases, features](product/vision.md)
- [Glossary](product/glossary.md)

## Architecture
- [Overview: context, components, dependencies, data flow, deployment](architecture/overview.md)
- [Configuration and policy layering](architecture/configuration.md)
- [Task lifecycle](architecture/task-lifecycle.md)
- [Discovery and planning](architecture/discovery-and-planning.md)
- [Agent lifecycle and execution](architecture/agent-execution.md)
- [AI providers](architecture/ai-providers.md)
- [Budget](architecture/budget.md)
- [Validation](architecture/validation.md)
- [Persistence, idempotency, error handling and recovery](architecture/persistence-and-recovery.md)
- [Observability and reporting](architecture/observability.md)
- [Extensibility](architecture/extensibility.md)
- [Architecture decision records](decisions/README.md)

## Security
- [Threat model and trust boundaries](security/threat-model.md)
- [Security policy](../SECURITY.md)

## Integrations
- [GitHub](integrations/github.md)
- [Review systems and HAIRS](integrations/review-systems.md)

## Development
- [Getting started: setup, build, test, debug](development/getting-started.md)
- [Coding conventions](development/coding-conventions.md)
- [Project structure](development/project-structure.md)
- [Extension development](development/extension-development.md)
- [Contributing](../CONTRIBUTING.md)

## Operations
- [Configuration reference](operations/configuration-reference.md)
- [GitHub Actions](operations/github-actions.md)
- [Authentication and secrets](operations/authentication-and-secrets.md)
- [Deployment and execution](operations/deployment.md)
- [Troubleshooting](operations/troubleshooting.md)
- [Logging and diagnostics](operations/logging-and-diagnostics.md)
- [CLI reference](reference/cli.md)

## Governance
- [Release strategy, versioning and compatibility](governance/release-and-versioning.md)
- [AI-generated contribution policy](governance/ai-contribution-policy.md)
- [Changelog](../CHANGELOG.md)

## Roadmap
- [Milestones, critical path and task tables](roadmap/roadmap.md)
- [Task definitions](roadmap/tasks/) · [machine-readable index](roadmap/tasks.json)
