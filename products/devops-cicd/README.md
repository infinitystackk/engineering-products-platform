# DevOps CI/CD product — first functional milestone

## What is implemented
- Platform-neutral pipeline plan v1.0 contract and JSON Schema.
- API validation endpoint: `POST /api/devops/pipelines/validate`.
- Allowlisted providers: GitHub Actions and Azure DevOps.
- Ordered stages: validate, build, test, scan, package, deploy.
- Declared environments: dev, test, staging, production.
- Duplicate stage/environment checks and environment reference validation.
- Production requires an approval gate and federated workload identity.
- Unknown properties are rejected; inline scripts and embedded secret values are not part of the contract.
- Unit and API tests cover accepted plans and important negative cases.

## Validate a plan
Send `examples/pipeline-plan.json` to the endpoint as JSON. The API returns 200 with `isValid=true` or 400 with structured validation errors.

## Security boundary
This endpoint validates declarative metadata only. It does not execute a pipeline, invoke a shell, create credentials, deploy infrastructure or change a cloud environment. Actual provider adapters must map approved plans to reviewed reusable templates, use OIDC/workload identity, resolve secrets from a secret manager, enforce protected environment approvals and keep production deployment disabled until an operator configures trust and RBAC.

## Provider adapter roadmap
- GitHub Actions: reusable workflow templates, pinned actions, least-privilege job permissions, environment protection and OIDC subject/audience restrictions.
- Azure DevOps: YAML templates, service connections using workload identity federation, protected environments/checks, scoped service-connection authorization and approvals.
- PowerShell: typed parameters, strict mode, input validation, structured logs, idempotency and Pester tests.
- Both providers: separate state and configuration per environment, artifact provenance, SBOM, policy checks, deployment evidence and rollback metadata.

## Current maturity
`demo` validation capability; no pipeline execution or production cloud integration is claimed.
