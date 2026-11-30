# Security Policy

BARC is designed to process untrusted repository content and, in later releases, to hold credentials that can
spend money and modify repositories. We take vulnerability reports seriously.

## Supported versions

BARC has not had a stable release. Only the **latest published pre-release** (currently the `0.1.0-alpha`
line built from `main`) receives security fixes. Older pre-releases are not patched.

| Version | Supported |
|---|---|
| latest `0.x` pre-release / `main` | Yes |
| any older pre-release | No |

## Reporting a vulnerability

Please report vulnerabilities **privately** through GitHub's private vulnerability reporting for this
repository ("Security" tab → "Report a vulnerability"). Enabling this feature on the repository is tracked as
[BARC-009](docs/roadmap/tasks/BARC-009.md); until it is enabled, open a public issue that asks the maintainers for
a private contact channel **without including any vulnerability details**.

Include, where possible:

- affected version or commit, and platform;
- a description of the issue and its impact;
- a minimal reproduction (for example a configuration file or command line);
- any suggested mitigation.

Do not include real credentials, personal data or third-party proprietary code in reports.

## What to expect

- Acknowledgement within 5 business days.
- An initial assessment (accepted / needs information / not a vulnerability) within 14 days.
- Coordinated disclosure: we aim to release a fix within 90 days of acknowledgement and will agree a disclosure
  date with you. Credit is given in the advisory unless you prefer otherwise.
- There is no bug bounty program.

## Scope

In scope:

- the code in this repository (`src/`), its build and CI configuration (`.github/`, `Directory.*.props`,
  `nuget.config`), and published artifacts once they exist;
- bypasses of documented security controls, for example: configuration that the validator accepts although it
  violates a documented rule (protected paths, policy ceilings, secret rejection), YAML constructs that evade the
  scanner, or resource exhaustion while parsing configuration.

Out of scope:

- vulnerabilities in third-party dependencies without a BARC-specific impact (report them upstream; we will update);
- behavior described as planned in the documentation but not yet implemented;
- social engineering and physical attacks.

## Security model: what BARC claims today

The bootstrap release (0.1.0-alpha) **only parses and validates configuration**. It does not call AI providers,
execute repository code, modify files, use network access or hold credentials. Its claims are limited to:

- repository configuration is treated as untrusted input: size-limited (256 KiB), strictly UTF-8, single
  document, depth-limited, with anchors, aliases, merge keys, explicit tags, complex keys and duplicate keys
  rejected before deserialization;
- unknown configuration keys are errors, so misspelled security settings are never silently ignored;
- values resembling well-known credential formats are rejected (a heuristic safety net, not a secret scanner);
- protected paths (`.barc/**`, `.github/**`, `**/.git/**`, `.gitmodules`, `**/.gitattributes`) cannot be configured as
  writable, and repository configuration cannot allow automatic authorization above `medium` risk;
- loading configuration never executes anything.

## What BARC does not claim today

- There is **no sandbox, no execution isolation, no budget enforcement and no central policy** yet. These are
  designed in [the threat model](docs/security/threat-model.md) and scheduled on the
  [roadmap](docs/roadmap/roadmap.md); documentation of them describes intended behavior, not guarantees.
- Release artifacts are not yet signed and carry no SBOM or provenance attestation
  ([BARC-105](docs/roadmap/tasks/BARC-105.md)).
- BARC has not had an external security review ([BARC-109](docs/roadmap/tasks/BARC-109.md)).
