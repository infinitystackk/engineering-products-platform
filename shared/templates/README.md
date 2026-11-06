# Product template contract v1.0

Templates are declarative data, not executable scripts. The schema is at `docs/contracts/product-template-1.0.schema.json`.

## Security rules
- A template may select only a tool and operation enumerated by the contract.
- Arguments are passed to a reviewed adapter as discrete argv values; never concatenate them into a shell command.
- Template parameters are validated against declared types, bounds, patterns and enum values before build scheduling.
- No template can request cloud credentials, environment variables, arbitrary paths, network destinations or shell snippets.
- The template registry is versioned and immutable after approval.
- Workers run with bounded CPU, memory, disk, process count and wall-clock time in an ephemeral sandbox.
- Build workers receive no production identity or credentials. OIDC federation is scoped to a per-job audience only when a later, reviewed provider integration requires it.
- Build output remains in private quarantine until scans, SBOM/provenance and approval gates pass.

## Included sample
`cloud-foundation-starter/1.0.0/template.json` demonstrates an allowlisted archive validation/package flow. It is a contract fixture; the API does not yet execute templates.
