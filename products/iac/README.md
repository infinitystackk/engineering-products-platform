# Infrastructure as Code product

## Functional slice
- Platform-neutral infrastructure plan v1.0 contract and JSON Schema.
- API validation: `POST /api/iac/plans/validate`.
- Azure, AWS and Google Cloud provider allowlist.
- Environment, module, resource capability and workload identity allowlists.
- Remote, encrypted, locked, environment-specific state declaration is mandatory.
- Production plans require an approval gate.
- Unknown fields are rejected, including embedded credentials, arbitrary commands and inline provider configuration.
- Unit and HTTP integration tests cover accepted provider plans and unsafe declarations.

## Example
Submit `examples/dev-azure-network.plan.json` to the API. Valid declarations return 200; invalid declarations return 400 with structured validation errors.

## Security boundary
The endpoint validates metadata only. It does not run Terraform, Bicep, CloudFormation, invoke a provider, access cloud credentials, create resources or apply plans. It is safe to use with demo data. No real cloud deployment is enabled.

## Architecture and provider mapping
Use capability contracts in the platform, but keep provider-native modules separate. Do not force Azure, AWS and GCP into a lowest-common-denominator resource model.

| Capability | Azure | AWS | Google Cloud |
|---|---|---|---|
| Network | VNet/subnets | VPC/subnets | VPC/subnets |
| Kubernetes | AKS | EKS | GKE |
| PostgreSQL | Azure Database for PostgreSQL | RDS PostgreSQL | Cloud SQL PostgreSQL |
| Object storage | Blob Storage | S3 | Cloud Storage |
| Registry | ACR | ECR | Artifact Registry |
| Identity | Managed Identity / OIDC federation | IAM OIDC federation | Workload Identity Federation |
| Secrets | Key Vault | Secrets Manager | Secret Manager |

## Provider-native starter module
Three separate Terraform network-baseline modules now exist under `infrastructure/terraform/providers/{azure,aws,gcp}/network-baseline`. Each creates a provider-native virtual network and private subnet and exposes `network_id` / `subnet_ids`. Azure expects an existing resource group. AWS and GCP use the provider's standard workload identity chain. A dedicated CI workflow runs formatting, backend-disabled initialization and validation for all three modules. These are code artifacts only; they have not been applied to any account.

## Required controls before real plan/apply
- Remote encrypted state with locking and provider/environment-specific keys.
- OIDC federation; no long-lived cloud keys or committed credentials.
- Separate cloud accounts/subscriptions/projects and role assignments by environment.
- Pull-request plan plus policy evaluation; protected approvals before apply.
- Least-privilege RBAC, immutable artifacts, audit logs and drift reporting.
- Destructive change review and explicit human approval.
- Pinned provider/module versions, signed provenance and vulnerability scanning.

## Current maturity
Functional plan-validation slice for demo. Provider-native Terraform modules, Bicep/CloudFormation implementations, plan generation, policy engine, drift detection and real apply adapters remain future work. Never infer cloud provisioning from a successful validation response.
